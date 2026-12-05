// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Buffers.Binary;
using DiscUtils.Fat;
using DiscUtils.Streams;

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// Reads and updates a Rediviva card image through a stream. The FAT partition
/// is edited with LTRData.DiscUtils.Fat (MIT), a DiscUtils fork that understands
/// long file names. The original DiscUtils.Fat package only accepts 8.3 names,
/// and the device tree files on a Rediviva card are longer than that.
/// The bootloader is written at a raw offset, the same way the image build uses dd.
/// This type does not know about Windows disks. The caller opens the stream, after locking the card.
/// </summary>
public sealed class CardSession : IDisposable
{
    private readonly Stream _disk;
    private readonly SliceStream _partition;
    private readonly FatFileSystem _fat;
    private bool _disposed;

    private CardSession(Stream disk, SliceStream partition, FatFileSystem fat)
    {
        _disk = disk;
        _partition = partition;
        _fat = fat;
    }

    /// <summary>
    /// Opens the REDIVIVA boot partition. Throws <see cref="CardException"/>
    /// when the first matching partition is not at 16 MiB or the label is wrong.
    /// Nothing is written.
    /// </summary>
    public static CardSession Open(Stream disk)
    {
        var (offset, byteLength) = FindBootPartition(disk);
        var partition = new SliceStream(disk, offset, byteLength);
        FatFileSystem fat;
        try
        {
            // Ownership.None: this session disposes the slice, and the caller owns the disk.
            fat = new FatFileSystem(partition, Ownership.None);
        }
        catch (Exception ex) when (ex is not CardException)
        {
            partition.Dispose();
            throw new CardException(
                CardProblem.NotARedivivaCard,
                "This card has no " + ImageLayout.BootPartitionLabel + " boot partition.");
        }

        var label = (fat.VolumeLabel ?? "").Trim();
        if (!string.Equals(label, ImageLayout.BootPartitionLabel, StringComparison.Ordinal))
        {
            fat.Dispose();
            partition.Dispose();
            throw new CardException(
                CardProblem.NotARedivivaCard,
                "This card has no " + ImageLayout.BootPartitionLabel + " boot partition.");
        }

        return new CardSession(disk, partition, fat);
    }

    /// <summary>True when the FAT partition has a bootloader directory. Nothing is written.</summary>
    public bool HasBootloaderDirectory()
    {
        ThrowIfDisposed();
        return _fat.DirectoryExists(ToFat(ImageLayout.BootloaderDirectory));
    }

    /// <summary>
    /// Writes the bootloader for <paramref name="memory"/> from the card's own
    /// bootloader directory, sets the overlay line to match, copies
    /// <paramref name="dtbFileName"/> to dtb.img, then reads the bootloader,
    /// the overlay line, and dtb.img back. The files are checked before the first change.
    /// The published image leaves the DDR4 bootloader at 8 KiB. A DDR3 choice
    /// is the same memory write as the repair tab: the DDR3 file from the
    /// bootloader directory replaces it, and the overlay line is added.
    /// The image file does not have to match <paramref name="memory"/>.
    /// </summary>
    public void Apply(MemoryKind memory, string dtbFileName)
    {
        EnsureBootEntry();
        EnsureDeviceTree(dtbFileName);
        ApplyMemory(memory);
        CopyDtb(dtbFileName);
    }

    /// <summary>
    /// Switches memory without touching dtb.img. The bootloader comes from the
    /// card's bootloader directory. The write is read back before this returns.
    /// </summary>
    public void ApplyMemory(MemoryKind memory)
    {
        EnsureBootEntry();
        var bootloader = ReadBundledBootloader(memory);
        WriteBootloader(bootloader);
        SetOverlay(memory == MemoryKind.Ddr3);
        VerifyMemory(memory, bootloader);
    }

    /// <summary>
    /// Changes the memory, the screen, or both. Null memory leaves the bootloader
    /// and the overlay line alone. A null or empty device tree leaves dtb.img alone.
    /// Memory is written and checked first. The screen copy is checked after that.
    /// </summary>
    public void ApplySwitch(MemoryKind? memory, string? dtbFileName)
    {
        if (memory is not null)
        {
            ApplyMemory(memory.Value);
        }

        if (!string.IsNullOrEmpty(dtbFileName))
        {
            CopyDtb(dtbFileName);
        }
    }

    /// <summary>The bootloader file for <paramref name="memory"/> on the FAT partition.</summary>
    public byte[] ReadBundledBootloader(MemoryKind memory)
    {
        ThrowIfDisposed();
        string name = memory == MemoryKind.Ddr3
            ? ImageLayout.Ddr3BootloaderFileName
            : ImageLayout.Ddr4BootloaderFileName;
        string path = ImageLayout.BootloaderDirectory + "/" + name;
        if (!HasBootloaderDirectory() || !_fat.FileExists(ToFat(path)))
        {
            throw new CardException(
                CardProblem.BootloaderMissing,
                "Reading the " + KindLabel(memory) + " bootloader. The boot partition has no " + path + ".");
        }

        var bytes = ReadFile(path);
        if (bytes.Length == 0)
        {
            throw new CardException(
                CardProblem.BootloaderMissing,
                "Reading the " + KindLabel(memory) + " bootloader. The file is empty.");
        }

        return bytes;
    }

    /// <summary>
    /// Reads the bootloader at 8 KiB and the overlay line, and throws when either
    /// does not match what was just written.
    /// </summary>
    public void VerifyMemory(MemoryKind memory, ReadOnlySpan<byte> expected)
    {
        ThrowIfDisposed();
        var onDisk = StreamBytes.ReadExactly(_disk, ImageLayout.BootloaderOffset, expected.Length);
        if (!onDisk.AsSpan().SequenceEqual(expected))
        {
            throw new CardException(
                CardProblem.BootloaderMismatch,
                "Checking the bootloader. The bytes at 8 KiB do not match the file that was written.");
        }

        bool overlay = ExtlinuxConf.HasDdr3Overlay(ReadText(ImageLayout.ExtlinuxPath));
        if (overlay != (memory == MemoryKind.Ddr3))
        {
            throw new CardException(
                CardProblem.OverlayMismatch,
                "Checking the boot line. The " + ImageBootloader.DisplayName(MemoryKind.Ddr3) + " overlay line is " + (overlay ? "still there" : "missing") + ".");
        }
    }

    private static string KindLabel(MemoryKind memory)
    {
        return ImageBootloader.DisplayName(memory);
    }

    /// <summary>True when extlinux/extlinux.conf is on the boot partition. Nothing is written.</summary>
    public bool HasBootEntry()
    {
        ThrowIfDisposed();
        return _fat.FileExists(ToFat(ImageLayout.ExtlinuxPath));
    }

    public void WriteBootloader(ReadOnlySpan<byte> bootloader)
    {
        ThrowIfDisposed();
        BootloaderRegion.Write(_disk, bootloader);
    }

    public void SetOverlay(bool includeDdr3)
    {
        ThrowIfDisposed();
        EnsureBootEntry();
        string text = ReadText(ImageLayout.ExtlinuxPath);
        string updated = ExtlinuxConf.SetDdr3Overlay(text, includeDdr3);
        WriteText(ImageLayout.ExtlinuxPath, updated);
    }

    /// <summary>
    /// Copies <paramref name="dtbFileName"/> onto dtb.img through the FAT volume,
    /// flushes, then reads dtb.img back. The read-back SHA-256 has to match the
    /// source file. A mismatch throws <see cref="CardProblem.DeviceTreeMismatch"/>.
    /// </summary>
    public void CopyDtb(string dtbFileName)
    {
        ThrowIfDisposed();
        EnsureDeviceTree(dtbFileName);
        var source = ReadFile(DeviceTreePath(dtbFileName));
        string sourceHash = Hashing.Sha256(source);
        WriteFile(ImageLayout.DtbImagePath, source);
        // The read-back opens the FAT volume again, so this flush has to land
        // before that read. A cached write would hide a short copy.
        _partition.Flush();
        byte[] readBack;
        try
        {
            readBack = ReadCommittedDtb();
        }
        catch (CardException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new CardException(
                CardProblem.DeviceTreeMismatch,
                "Checking dtb.img. The file could not be read back. " + ex.Message);
        }

        if (!string.Equals(Hashing.Sha256(readBack), sourceHash, StringComparison.Ordinal))
        {
            throw new CardException(
                CardProblem.DeviceTreeMismatch,
                "Checking dtb.img. The file read back does not match " + dtbFileName + ".");
        }
    }

    public CardState Inspect(IReadOnlyList<BootloaderReference>? references = null)
    {
        ThrowIfDisposed();
        var combined = new List<BootloaderReference>();
        AddOnCardBootloader(combined, MemoryKind.Ddr3);
        AddOnCardBootloader(combined, MemoryKind.Ddr4);
        if (references is not null)
        {
            combined.AddRange(references);
        }

        var match = BootloaderRegion.Identify(_disk, combined);

        bool overlay = false;
        if (_fat.FileExists(ToFat(ImageLayout.ExtlinuxPath)))
        {
            overlay = ExtlinuxConf.HasDdr3Overlay(ReadText(ImageLayout.ExtlinuxPath));
        }

        bool dtbMissing = !_fat.FileExists(ToFat(ImageLayout.DtbImagePath));
        var files = ListDeviceTreeFiles();
        IReadOnlyList<string> matched = dtbMissing
            ? []
            : MatchDeviceTrees(ReadFile(ImageLayout.DtbImagePath), files);

        return new CardState(
            match.Name,
            match.Sha256,
            match.Matched,
            overlay,
            dtbMissing,
            matched,
            files);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _fat.Dispose();
        _partition.Dispose();
        _disposed = true;
    }

    private void EnsureBootEntry()
    {
        if (!_fat.FileExists(ToFat(ImageLayout.ExtlinuxPath)))
        {
            throw new CardException(
                CardProblem.BootEntryMissing,
                "The boot partition has no extlinux/extlinux.conf.");
        }
    }

    private void EnsureDeviceTree(string dtbFileName)
    {
        if (string.IsNullOrWhiteSpace(dtbFileName) || dtbFileName.Contains('/', StringComparison.Ordinal)
            || dtbFileName.Contains('\\', StringComparison.Ordinal))
        {
            throw new CardException(
                CardProblem.DeviceTreeMissing,
                "The image has no device tree named " + dtbFileName + ".");
        }

        if (!_fat.FileExists(ToFat(DeviceTreePath(dtbFileName))))
        {
            throw new CardException(
                CardProblem.DeviceTreeMissing,
                "The image has no device tree named " + dtbFileName + ".");
        }
    }

    private List<string> ListDeviceTreeFiles()
    {
        var names = new List<string>();
        string directory = ToFat(ImageLayout.DeviceTreeDirectory);
        if (!_fat.DirectoryExists(directory))
        {
            return names;
        }

        foreach (var path in _fat.GetFiles(directory))
        {
            string name = Path.GetFileName(path.Replace('\\', '/'));
            if (name.Length == 0 || name == "." || name == "..")
            {
                continue;
            }

            names.Add(name);
        }

        names.Sort(StringComparer.Ordinal);
        return names;
    }

    /// <summary>
    /// Every file in <paramref name="files"/> whose bytes equal <paramref name="dtbImage"/>.
    /// The names stay in the order of <paramref name="files"/>, which is sorted.
    /// </summary>
    private List<string> MatchDeviceTrees(byte[] dtbImage, IReadOnlyList<string> files)
    {
        string wanted = Hashing.Sha256(dtbImage);
        var matched = new List<string>();
        foreach (var file in files)
        {
            if (Hashing.Sha256(ReadFile(DeviceTreePath(file))) == wanted)
            {
                matched.Add(file);
            }
        }

        return matched;
    }

    /// <summary>
    /// dtb.img as a newly opened FAT volume sees it, after the copy was flushed.
    /// </summary>
    private byte[] ReadCommittedDtb()
    {
        using var slice = new SliceStream(_disk, ImageLayout.FatPartitionOffset, _partition.Length);
        using var fat = new FatFileSystem(slice, Ownership.None);
        string path = ToFat(ImageLayout.DtbImagePath);
        if (!fat.FileExists(path))
        {
            throw new CardException(
                CardProblem.DeviceTreeMismatch,
                "Checking dtb.img. The file was not on the card after the copy.");
        }

        using var stream = fat.OpenFile(path, FileMode.Open, FileAccess.Read);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static string DeviceTreePath(string fileName)
    {
        return ImageLayout.DeviceTreeDirectory + "/" + fileName;
    }

    private void AddOnCardBootloader(List<BootloaderReference> list, MemoryKind memory)
    {
        string name = memory == MemoryKind.Ddr3
            ? ImageLayout.Ddr3BootloaderFileName
            : ImageLayout.Ddr4BootloaderFileName;
        string path = ImageLayout.BootloaderDirectory + "/" + name;
        if (!_fat.FileExists(ToFat(path)))
        {
            return;
        }

        var bytes = ReadFile(path);
        if (bytes.Length == 0)
        {
            return;
        }

        list.Add(new BootloaderReference(ImageBootloader.KindName(memory), bytes));
    }

    /// <summary>DiscUtils stores FAT paths with backslashes.</summary>
    private static string ToFat(string logicalPath)
    {
        return logicalPath.Replace('/', '\\');
    }

    private byte[] ReadFile(string path)
    {
        using var stream = _fat.OpenFile(path.Contains('\\') ? path : ToFat(path), FileMode.Open, FileAccess.Read);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private string ReadText(string logicalPath)
    {
        return System.Text.Encoding.UTF8.GetString(ReadFile(logicalPath));
    }

    private void WriteFile(string logicalPath, ReadOnlySpan<byte> data)
    {
        using var stream = _fat.OpenFile(ToFat(logicalPath), FileMode.Create, FileAccess.ReadWrite);
        stream.Write(data);
        stream.Flush();
    }

    private void WriteText(string logicalPath, string text)
    {
        WriteFile(logicalPath, System.Text.Encoding.UTF8.GetBytes(text));
    }

    private static (long Offset, long ByteLength) FindBootPartition(Stream disk)
    {
        if (!disk.CanSeek || disk.Length < 512)
        {
            throw new CardException(CardProblem.NotARedivivaCard, "This card has no " + ImageLayout.BootPartitionLabel + " boot partition.");
        }

        var mbr = StreamBytes.ReadExactly(disk, 0, 512);
        if (mbr[510] != 0x55 || mbr[511] != 0xAA)
        {
            throw new CardException(CardProblem.NotARedivivaCard, "This card has no " + ImageLayout.BootPartitionLabel + " boot partition.");
        }

        for (int index = 0; index < 4; index++)
        {
            int entry = 446 + (index * 16);
            uint startLba = BinaryPrimitives.ReadUInt32LittleEndian(mbr.AsSpan(entry + 8, 4));
            uint sectorCount = BinaryPrimitives.ReadUInt32LittleEndian(mbr.AsSpan(entry + 12, 4));
            if (startLba == 0 || sectorCount == 0)
            {
                continue;
            }

            long offset = startLba * 512L;
            if (offset != ImageLayout.FatPartitionOffset)
            {
                continue;
            }

            long byteLength = sectorCount * 512L;
            if (offset + byteLength > disk.Length)
            {
                throw new CardException(CardProblem.NotARedivivaCard, "This card has no " + ImageLayout.BootPartitionLabel + " boot partition.");
            }

            return (offset, byteLength);
        }

        throw new CardException(CardProblem.NotARedivivaCard, "This card has no " + ImageLayout.BootPartitionLabel + " boot partition.");
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(CardSession));
        }
    }
}
