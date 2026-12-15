// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Globalization;
using System.Text;
using RedivivaFlasher.Core.Disk;

namespace RedivivaFlasher.Platform.Linux;

/// <summary>One mounted filesystem whose block device belongs to a disk.</summary>
internal readonly record struct MountedVolume(string Source, string MountPoint);

/// <summary>
/// Reads a Linux /sys/block tree and /proc/mounts text and turns them into
/// <see cref="DiskInfo"/> rows. Nothing here opens a
/// device or needs root, so tests can point it at a temporary folder.
/// </summary>
internal static class LinuxBlockCatalog
{
    /// <summary>
    /// Mount points that mean "this disk holds the running system". A card
    /// shows up under /media or /run/media, which are not in this list.
    /// </summary>
    private static readonly string[] SystemMounts =
    [
        "/",
        "/boot",
        "/boot/efi",
        "/efi",
        "/usr",
        "/var",
        "/home",
        "/opt",
        "/nix",
        "/snap",
    ];

    /// <summary>Whole disks that <see cref="DiskSafety.CheckList"/> accepts.</summary>
    public static IReadOnlyList<DiskInfo> ListRemovable(
        string sysBlockDirectory,
        string mountsText,
        string byIdDirectory)
    {
        var listed = new List<DiskInfo>();
        foreach (var disk in ReadAll(sysBlockDirectory, mountsText, byIdDirectory))
        {
            if (DiskSafety.CheckList(disk).Allowed)
            {
                listed.Add(disk);
            }
        }

        return listed;
    }

    /// <summary>
    /// Every whole disk the tree describes, including ones the safety rules
    /// refuse. The window uses <see cref="ListRemovable"/>. Tests use this
    /// to see why a disk was left out.
    /// </summary>
    public static IReadOnlyList<DiskInfo> ReadAll(
        string sysBlockDirectory,
        string mountsText,
        string byIdDirectory)
    {
        if (!Directory.Exists(sysBlockDirectory))
        {
            throw new IOException("Listing disks. " + sysBlockDirectory + " is not there.");
        }

        var system = SystemDiskNames(mountsText);
        var found = new List<DiskInfo>();
        foreach (string directory in Directory.EnumerateDirectories(sysBlockDirectory))
        {
            string name = Path.GetFileName(directory);
            // Partitions live under the disk (sda/sda1) and sometimes beside
            // it. DiskOf("sda1") is "sda", so a partition name fails this test.
            if (!string.Equals(DiskOf(name), name, StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                DiskInfo? info = Describe(directory, name, system, byIdDirectory);
                if (info is not null)
                {
                    found.Add(info);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // One unreadable device should not hide the card.
            }
        }

        found.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        return found;
    }

    /// <summary>
    /// The disk the caller confirmed, read again from a fresh list.
    /// A write also requires the size to still match. The id match is the
    /// identity: a disk that is no longer listed cannot be opened.
    /// The id is already the by-id name or /dev/name. This method does not
    /// resolve symlinks. ChooseDeviceId followed those links while listing.
    /// </summary>
    public static DiskInfo RequireCurrent(
        IReadOnlyList<DiskInfo> listed,
        DiskInfo confirmed,
        WriteAuthorization? authorization)
    {
        DiskInfo? current = null;
        foreach (var candidate in listed)
        {
            if (string.Equals(candidate.Id, confirmed.Id, StringComparison.Ordinal))
            {
                current = candidate;
                break;
            }
        }

        if (current is null)
        {
            throw new DiskSafetyException(
                "Opening the disk. This disk is not removable.");
        }

        if (authorization is null)
        {
            var decision = DiskSafety.CheckList(current);
            if (!decision.Allowed)
            {
                throw new DiskSafetyException(
                    decision.Reason ?? "This disk is not removable.");
            }

            return current;
        }

        if (current.SizeBytes != confirmed.SizeBytes)
        {
            throw new DiskSafetyException(
                "The disk size changed. Refresh the list and confirm the card again.");
        }

        DiskSafety.EnsureCanWrite(current, authorization);
        return current;
    }

    /// <summary>
    /// Whole-disk name for a kernel device name. "sda1" and "nvme0n1p2"
    /// return the disk. "nvme0n10" stays "nvme0n10", so it is not treated as
    /// a partition of "nvme0n1". Loop, ram, zram, dm, md, and optical names
    /// return null: they are not cards. mmcblkNbootN and mmcblkNrpmb return
    /// null too. Those are eMMC areas, not the card the user inserted.
    /// </summary>
    public static string? DiskOf(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        if (name.StartsWith("nvme", StringComparison.Ordinal))
        {
            int split = name.LastIndexOf('p');
            if (split > 0 && IsAllDigits(name.AsSpan(split + 1)) && IsNvmeDisk(name[..split]))
            {
                return name[..split];
            }

            return IsNvmeDisk(name) ? name : null;
        }

        if (name.StartsWith("mmcblk", StringComparison.Ordinal))
        {
            if (IsMmcSpecial(name))
            {
                return null;
            }

            int split = name.LastIndexOf('p');
            if (split > 0 && IsAllDigits(name.AsSpan(split + 1)) && IsMmcDisk(name[..split]))
            {
                return name[..split];
            }

            return IsMmcDisk(name) ? name : null;
        }

        int digits = name.Length;
        while (digits > 0 && char.IsDigit(name[digits - 1]))
        {
            digits--;
        }

        if (digits == 0)
        {
            return null;
        }

        string stem = name[..digits];
        return IsLetterDisk(stem) ? stem : null;
    }

    /// <summary>Kernel names of disks that have a system mount on them.</summary>
    public static HashSet<string> SystemDiskNames(string mountsText)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var volume in ParseMounts(mountsText))
        {
            if (!IsSystemMount(volume.MountPoint))
            {
                continue;
            }

            string? node = KernelNameOfSource(volume.Source);
            string? disk = node is null ? null : DiskOf(node);
            if (disk is not null)
            {
                names.Add(disk);
            }
        }

        return names;
    }

    /// <summary>
    /// Mounts whose device is this whole disk or one of its partitions.
    /// Longest mount point first, so a nested mount is dropped before its parent.
    /// </summary>
    public static IReadOnlyList<MountedVolume> MountsOnDisk(string mountsText, string kernelName)
    {
        var found = new List<MountedVolume>();
        foreach (var volume in ParseMounts(mountsText))
        {
            string? node = KernelNameOfSource(volume.Source);
            if (node is null)
            {
                continue;
            }

            if (!string.Equals(DiskOf(node), kernelName, StringComparison.Ordinal))
            {
                continue;
            }

            found.Add(volume);
        }

        found.Sort((a, b) => b.MountPoint.Length.CompareTo(a.MountPoint.Length));
        return found;
    }

    /// <summary>
    /// Last path piece of a /dev node, after following symlinks. A by-id or
    /// by-uuid path becomes "sda1". A path that is not under /dev is ignored,
    /// which drops tmpfs, overlay, and the other non-disk mounts.
    /// </summary>
    public static string? KernelNameOfSource(string source)
    {
        if (string.IsNullOrWhiteSpace(source) || !source.StartsWith("/dev/", StringComparison.Ordinal))
        {
            return null;
        }

        return FinalFileName(source);
    }

    private static DiskInfo? Describe(
        string directory,
        string kernelName,
        HashSet<string> systemDisks,
        string byIdDirectory)
    {
        // device/type "5" is a SCSI CD/DVD. A USB optical drive is still not a card.
        string type = ReadTrim(Path.Combine(directory, "device", "type"));
        if (type == "5")
        {
            return null;
        }

        // The removable file is not the decision. Built-in SD readers often
        // contain 0, and a hot-plug bay can contain 1. A card is a USB device
        // (the usual reader) or an MMC device whose type is SD (the built-in
        // slot). eMMC reports MMC and stays fixed, so internal storage is
        // not offered when it is not the system disk either.
        bool usb = IsUsb(directory);
        bool sdCard = string.Equals(type, "SD", StringComparison.OrdinalIgnoreCase);
        bool removable = usb || sdCard;
        long size = ReadSize(directory);

        return new DiskInfo
        {
            Id = ChooseDeviceId(kernelName, byIdDirectory),
            Name = ModelName(directory, kernelName),
            SizeBytes = size,
            IsRemovable = removable,
            IsSystemDisk = systemDisks.Contains(kernelName),
            IsFixed = !removable
        };
    }

    /// <summary>
    /// /dev/disk/by-id name when one points at this whole disk. usb- wins over
    /// wwn- and the other aliases, then the name sorts so the choice is stable.
    /// Partition links (the ones with "-part") are skipped.
    /// </summary>
    private static string ChooseDeviceId(string kernelName, string byIdDirectory)
    {
        string fallback = "/dev/" + kernelName;
        if (!Directory.Exists(byIdDirectory))
        {
            return fallback;
        }

        string? bestName = null;
        int bestRank = int.MaxValue;
        try
        {
            foreach (string link in Directory.EnumerateFiles(byIdDirectory))
            {
                string name = Path.GetFileName(link);
                if (name.Contains("-part", StringComparison.Ordinal))
                {
                    continue;
                }

                string? target = FinalFileName(link);
                if (!string.Equals(target, kernelName, StringComparison.Ordinal))
                {
                    continue;
                }

                int rank = IdRank(name);
                if (bestName is null
                    || rank < bestRank
                    || (rank == bestRank && string.CompareOrdinal(name, bestName) < 0))
                {
                    bestName = name;
                    bestRank = rank;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return fallback;
        }

        if (bestName is null)
        {
            return fallback;
        }

        return "/dev/disk/by-id/" + bestName;
    }

    private static int IdRank(string name)
    {
        if (name.StartsWith("usb-", StringComparison.Ordinal))
        {
            return 0;
        }

        if (name.StartsWith("mmc-", StringComparison.Ordinal))
        {
            return 1;
        }

        if (name.StartsWith("ata-", StringComparison.Ordinal))
        {
            return 2;
        }

        if (name.StartsWith("scsi-", StringComparison.Ordinal))
        {
            return 3;
        }

        // wwn-, nvme-eui, virtio-, and the rest are stable but less readable.
        return 4;
    }

    private static bool IsUsb(string blockDirectory)
    {
        // /sys/block/sdc is a symlink into /sys/devices/.../block/sdc.
        // device is a relative symlink from that real directory, usually
        // ../../../12:0:0:1. Joining that text onto /sys/block/sdc and
        // collapsing ".." walks up to / and never sees the usb2 directory.
        string? realBlock = RealPath(blockDirectory);
        if (realBlock is null)
        {
            return false;
        }

        string? current = ResolvedDevice(realBlock);
        for (int hop = 0; current is not null && hop < 24; hop++)
        {
            string modalias = Path.Combine(current, "modalias");
            if (File.Exists(modalias))
            {
                string text = ReadTrim(modalias);
                if (text.StartsWith("usb:", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            if (PathHasUsb(Path.GetFileName(current)))
            {
                return true;
            }

            string? parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent) || parent == current)
            {
                break;
            }

            current = parent;
        }

        return false;
    }

    /// <summary>
    /// The device directory the block's device link points at. The link is
    /// resolved from <paramref name="realBlock"/>, which has already had its
    /// own symlinks followed.
    /// </summary>
    private static string? ResolvedDevice(string realBlock)
    {
        string devicePath = Path.Combine(realBlock, "device");
        string raw;
        try
        {
            raw = new FileInfo(devicePath).LinkTarget ?? "";
        }
        catch (IOException)
        {
            raw = "";
        }

        if (raw.Length > 0)
        {
            return Path.IsPathRooted(raw)
                ? RealPath(raw)
                : RealPath(Path.Combine(realBlock, raw));
        }

        if (Directory.Exists(devicePath))
        {
            return RealPath(devicePath);
        }

        return realBlock;
    }

    /// <summary>
    /// The path after every symlink has been followed, the way readlink -f
    /// does it. A relative target is joined to the directory that contains
    /// the link, after that directory has been resolved. Path.GetFullPath is
    /// only used once the directory is real, so ".." stays inside it.
    /// </summary>
    private static string? RealPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string absolute = Path.IsPathRooted(path) ? path : Path.GetFullPath(path);
        return WalkReal(absolute, 0);
    }

    private static string? WalkReal(string absolute, int hops)
    {
        string root = Path.GetPathRoot(absolute) ?? "/";
        string body = absolute.Length > root.Length ? absolute[root.Length..] : "";
        string[] segments = body.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        string built = root.TrimEnd('/', '\\');
        if (built.Length == 0)
        {
            built = "/";
        }

        for (int i = 0; i < segments.Length; i++)
        {
            string segment = segments[i];
            if (segment.Length == 0 || segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (built != "/")
                {
                    string? parent = Path.GetDirectoryName(built);
                    built = string.IsNullOrEmpty(parent) ? "/" : parent;
                }

                continue;
            }

            string next = built == "/" ? "/" + segment : Path.Combine(built, segment);
            string? link;
            try
            {
                link = new FileInfo(next).LinkTarget;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }

            if (link is null)
            {
                built = next;
                continue;
            }

            if (++hops > 40)
            {
                return null;
            }

            var restarted = new StringBuilder();
            if (Path.IsPathRooted(link))
            {
                restarted.Append(link);
            }
            else
            {
                restarted.Append(built);
                restarted.Append('/');
                restarted.Append(link);
            }

            for (int j = i + 1; j < segments.Length; j++)
            {
                restarted.Append('/');
                restarted.Append(segments[j]);
            }

            // built has no symlink left in it, so collapsing ".." here stays
            // in that real directory. The next walk follows whatever the
            // link landed on.
            return WalkReal(Path.GetFullPath(restarted.ToString()), hops);
        }

        return built;
    }

    /// <summary>A path segment "usb" or "usb1", which is how sysfs names a USB bus.</summary>
    private static bool PathHasUsb(string path)
    {
        foreach (string part in path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.Equals("usb", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (part.Length > 3
                && part.StartsWith("usb", StringComparison.OrdinalIgnoreCase)
                && char.IsDigit(part[3]))
            {
                return true;
            }
        }

        return false;
    }

    private static string ModelName(string directory, string kernelName)
    {
        string vendor = ReadTrim(Path.Combine(directory, "device", "vendor"));
        string model = ReadTrim(Path.Combine(directory, "device", "model"));
        if (model.Length == 0)
        {
            // MMC devices publish the card name here instead of model.
            model = ReadTrim(Path.Combine(directory, "device", "name"));
        }

        if (vendor.Length > 0 && model.Length > 0 && !model.StartsWith(vendor, StringComparison.Ordinal))
        {
            return vendor + " " + model;
        }

        if (model.Length > 0)
        {
            return model;
        }

        if (vendor.Length > 0)
        {
            return vendor;
        }

        return kernelName;
    }

    /// <summary>
    /// sysfs "size" is the number of 512-byte sectors, including on disks
    /// whose logical sector is 4096. The value is what the kernel exports.
    /// </summary>
    private static long ReadSize(string directory)
    {
        string text = ReadTrim(Path.Combine(directory, "size"));
        if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long sectors) || sectors < 0)
        {
            return 0;
        }

        return sectors * 512L;
    }

    private static bool IsSystemMount(string mount)
    {
        if (mount.Length > 1 && mount.EndsWith('/'))
        {
            mount = mount.TrimEnd('/');
        }

        foreach (string system in SystemMounts)
        {
            if (string.Equals(mount, system, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static List<MountedVolume> ParseMounts(string mountsText)
    {
        var volumes = new List<MountedVolume>();
        string[] lines = mountsText.Split('\n');
        foreach (string line in lines)
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            // /proc/mounts separates fields with spaces. A space inside a
            // path is the three characters \040, so splitting on ' ' is exact.
            string[] fields = line.Split(' ');
            if (fields.Length < 2)
            {
                continue;
            }

            volumes.Add(new MountedVolume(Unescape(fields[0]), Unescape(fields[1])));
        }

        return volumes;
    }

    private static string Unescape(string value)
    {
        if (!value.Contains('\\', StringComparison.Ordinal))
        {
            return value;
        }

        var built = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 3 < value.Length
                && IsOctal(value[i + 1]) && IsOctal(value[i + 2]) && IsOctal(value[i + 3]))
            {
                int code = ((value[i + 1] - '0') << 6) | ((value[i + 2] - '0') << 3) | (value[i + 3] - '0');
                built.Append((char)code);
                i += 3;
            }
            else
            {
                built.Append(value[i]);
            }
        }

        return built.ToString();
    }

    private static string? FinalFileName(string path)
    {
        // by-id and by-uuid links are relative (../../sda1). Resolve them
        // from the real directory that holds the link, same as the block
        // device link. A missing /dev node still yields its file name.
        string? real = RealPath(path);
        if (real is null)
        {
            return null;
        }

        string name = Path.GetFileName(real);
        return name.Length == 0 ? null : name;
    }

    private static string ReadTrim(string path)
    {
        if (!File.Exists(path))
        {
            return "";
        }

        return File.ReadAllText(path).Trim();
    }

    private static bool IsNvmeDisk(string name)
    {
        // nvme0n1. The 'n' is the namespace, not a partition. The partition
        // is the 'p' that DiskOf strips before this runs.
        if (!name.StartsWith("nvme", StringComparison.Ordinal))
        {
            return false;
        }

        int i = 4;
        if (!TakeDigits(name, ref i) || i >= name.Length || name[i] != 'n')
        {
            return false;
        }

        i++;
        if (!TakeDigits(name, ref i))
        {
            return false;
        }

        return i == name.Length;
    }

    private static bool IsMmcDisk(string name)
    {
        if (!name.StartsWith("mmcblk", StringComparison.Ordinal))
        {
            return false;
        }

        int i = 6;
        if (!TakeDigits(name, ref i))
        {
            return false;
        }

        return i == name.Length;
    }

    /// <summary>mmcblk0boot0, mmcblk0boot1, mmcblk0rpmb.</summary>
    private static bool IsMmcSpecial(string name)
    {
        if (!name.StartsWith("mmcblk", StringComparison.Ordinal))
        {
            return false;
        }

        int i = 6;
        if (!TakeDigits(name, ref i) || i >= name.Length)
        {
            return false;
        }

        string tail = name[i..];
        if (tail == "rpmb")
        {
            return true;
        }

        if (tail.StartsWith("boot", StringComparison.Ordinal) && tail.Length > 4 && IsAllDigits(tail.AsSpan(4)))
        {
            return true;
        }

        return false;
    }

    /// <summary>sdX, vdX, hdX, xvdX. The letters after the prefix are the disk, and the digits are the partition.</summary>
    private static bool IsLetterDisk(string name)
    {
        string[] prefixes = ["xvd", "sd", "vd", "hd"];
        foreach (string prefix in prefixes)
        {
            if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length == prefix.Length)
            {
                continue;
            }

            for (int i = prefix.Length; i < name.Length; i++)
            {
                if (name[i] is < 'a' or > 'z')
                {
                    return false;
                }
            }

            return true;
        }

        return false;
    }

    private static bool TakeDigits(string name, ref int index)
    {
        int start = index;
        while (index < name.Length && char.IsDigit(name[index]))
        {
            index++;
        }

        return index > start;
    }

    private static bool IsAllDigits(ReadOnlySpan<char> text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        foreach (char c in text)
        {
            if (!char.IsDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsOctal(char c) => c is >= '0' and <= '7';
}
