// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Disk;
using RedivivaFlasher.Platform.Linux;

namespace RedivivaFlasher.Linux.Tests;

/// <summary>
/// A fake /sys/block. Each disk is a symlink into sys/devices/.../block/name,
/// and device is a relative symlink from that real directory. That is how
/// the kernel publishes a disk. Nothing here is a real device.
/// </summary>
public class LinuxBlockCatalogTests : IDisposable
{
    private readonly string _root;
    private readonly string _block;
    private readonly string _byId;

    public LinuxBlockCatalogTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "rediviva-sysfs-" + Guid.NewGuid().ToString("N"));
        _block = Path.Combine(_root, "sys", "block");
        _byId = Path.Combine(_root, "dev", "disk", "by-id");
        Directory.CreateDirectory(_block);
        Directory.CreateDirectory(_byId);

        // USB card reader. The block entry is a symlink, and device is relative.
        // removable=1, and a by-id name that should win over wwn-.
        AddUsb("sda", 32_000_000_000, "1", "usb1", "Generic", "Flash Reader   ", "usb-Generic_Flash_Reader-0:0");
        File.CreateSymbolicLink(
            Path.Combine(_byId, "wwn-0x5000cca0deadbeef"),
            "../../sda");
        File.CreateSymbolicLink(
            Path.Combine(_byId, "usb-Generic_Flash_Reader-0:0-part1"),
            "../../sda1");
        Directory.CreateDirectory(Path.Combine(_block, "sda", "sda1"));
        File.WriteAllText(Path.Combine(_block, "sda", "sda1", "partition"), "1\n");

        // The same partition name beside the disk, as /sys/class/block would show it.
        // It must not become its own disk.
        AddUsb("sda1", 31_000_000_000, "1", "usb9", "Generic", "Not A Disk", null);

        // Built-in SD slot. The kernel says removable=0. The type file says SD.
        AddMmc("mmcblk0", 64_000_000_000, "0", "SD", "SU64G");
        Directory.CreateDirectory(Path.Combine(_block, "mmcblk0", "mmcblk0p1"));

        // eMMC. Not a card, even though the name is mmcblkN.
        AddMmc("mmcblk1", 16_000_000_000, "0", "MMC", "EMMC");

        // A second SD slot that the machine booted... no, /home is on it, so it is the system.
        AddMmc("mmcblk2", 32_000_000_000, "0", "SD", "HOME");

        // USB reader that reports removable=0, larger than 512 GB.
        long big = (ImageLayout.LargeDiskBytes / 512 + 1) * 512;
        AddUsb("sdb", big, "0", "usb2", "Big", "Reader", "usb-Big_Reader-0:0");

        // The reported reader. device/type is 0, removable is 1, and there is
        // no modalias on the SCSI device. usb2 is only a parent of the real path.
        // The empty slot on the same reader has no media, so its size is 0.
        string reader =
            "pci0000:00/0000:00:02.1/0000:05:00.0/0000:06:08.0/0000:0c:00.0/0000:0d:0c.0/0000:14:00.0/usb2/2-6/2-6:1.0/host12/target12:0:0";
        AddReader(reader + "/12:0:0:1", "sdc", 57_600_000_000, "USB3.0 CRW -SD");
        AddReader(reader + "/12:0:0:0", "sdf", 0, "USB3.0 CRW -SD");

        // USB disk that holds /boot. Removable, and still the system disk.
        AddUsb("sdd", 16_000_000_000, "1", "usb3", "Boot", "Disk", "usb-Boot_Disk-0:0");

        // USB optical drive. Type 5 is a CD/DVD, so it is not a card.
        AddUsb("sde", 4_000_000_000, "1", "usb4", "Opt", "Drive", "usb-Opt_Drive-0:0");
        File.WriteAllText(Path.Combine(_block, "sde", "device", "type"), "5\n");

        // Internal NVMe that holds /.
        AddPlain("nvme0n1", 256_000_000_000, "0", "Samsung SSD");

        // Names that are never cards. A tempting removable=1 must not list them.
        foreach (string name in new[] { "loop0", "ram0", "zram0", "dm-0", "md0", "sr0", "mmcblk0boot0", "mmcblk0rpmb" })
        {
            string dir = Path.Combine(_block, name);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "removable"), "1\n");
            File.WriteAllText(Path.Combine(dir, "size"), "1000000\n");
        }
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_usb_card_reader_is_listed_with_its_by_id_name()
    {
        DiskInfo disk = One(Listed(), d => d.Name == "Generic Flash Reader");

        Assert.Equal("/dev/disk/by-id/usb-Generic_Flash_Reader-0:0", disk.Id);
        Assert.Equal(32_000_000_000, disk.SizeBytes);
        Assert.True(disk.IsRemovable);
        Assert.False(disk.IsFixed);
        Assert.False(disk.IsSystemDisk);
        Assert.True(DiskSafety.CheckList(disk).Allowed);
        Assert.Equal(disk.SizeText + ", " + disk.Id, disk.ChoiceSummary);
    }

    [Fact]
    public void A_usb_sd_reader_behind_a_block_symlink_is_listed()
    {
        // Resolving device from the /sys/block path, instead of the real
        // directory, climbs out of sys and misses usb2. The reader is then
        // left off the list.
        DiskInfo disk = One(Listed(), d => d.Id == "/dev/sdc");

        Assert.Equal("USB3.0 CRW -SD", disk.Name);
        Assert.Equal(57_600_000_000, disk.SizeBytes);
        Assert.True(disk.IsRemovable);
        Assert.False(disk.IsFixed);
        Assert.False(disk.IsSystemDisk);
        Assert.True(DiskSafety.CheckList(disk).Allowed);

        DiskInfo empty = One(All(), d => d.Id == "/dev/sdf");
        Assert.Equal(0, empty.SizeBytes);
        Assert.Equal("This disk has no size.", DiskSafety.CheckList(empty).Reason);
        Assert.DoesNotContain(Listed(), d => d.Id == "/dev/sdf");
    }

    [Fact]
    public void A_built_in_sd_reader_with_removable_0_is_listed()
    {
        DiskInfo disk = One(Listed(), d => d.Id == "/dev/mmcblk0");

        Assert.Equal("SU64G", disk.Name);
        Assert.Equal(64_000_000_000, disk.SizeBytes);
        Assert.True(disk.IsRemovable);
        Assert.False(disk.IsSystemDisk);
        Assert.True(DiskSafety.CheckList(disk).Allowed);
    }

    [Fact]
    public void The_system_disk_is_not_listed()
    {
        IReadOnlyList<DiskInfo> all = All();
        DiskInfo nvme = One(all, d => d.Id == "/dev/nvme0n1");
        Assert.True(nvme.IsSystemDisk);
        Assert.False(nvme.IsRemovable);
        Assert.Equal("This disk is the system disk.", DiskSafety.CheckList(nvme).Reason);

        // /boot on a USB disk, and /home on a built-in SD slot, are system disks too.
        DiskInfo boot = One(all, d => d.Name == "Boot Disk");
        Assert.True(boot.IsRemovable);
        Assert.True(boot.IsSystemDisk);
        Assert.DoesNotContain(Listed(), d => d.Id == boot.Id);

        DiskInfo home = One(all, d => d.Name == "HOME");
        Assert.True(home.IsSystemDisk);
        Assert.DoesNotContain(Listed(), d => d.Id == home.Id);
        Assert.DoesNotContain(Listed(), d => d.Id == nvme.Id);
    }

    [Fact]
    public void A_loop_device_is_not_listed()
    {
        Assert.Null(LinuxBlockCatalog.DiskOf("loop0"));
        Assert.DoesNotContain(All(), d => d.Id == "/dev/loop0");
        Assert.DoesNotContain(Listed(), d => d.Id.Contains("loop", StringComparison.Ordinal));
    }

    [Fact]
    public void A_partition_is_not_listed()
    {
        Assert.Equal("sda", LinuxBlockCatalog.DiskOf("sda1"));
        Assert.NotEqual("sda1", LinuxBlockCatalog.DiskOf("sda1"));
        Assert.DoesNotContain(All(), d => d.Id.EndsWith("sda1", StringComparison.Ordinal));
        Assert.DoesNotContain(Listed(), d => d.Name == "Not A Disk");
    }

    [Fact]
    public void A_disk_larger_than_512_gb_is_listed_and_needs_the_extra_confirmation()
    {
        DiskInfo disk = One(Listed(), d => d.Name == "Big Reader");

        Assert.True(disk.SizeBytes > ImageLayout.LargeDiskBytes);
        Assert.True(disk.NeedsLargeDiskConfirmation);
        Assert.True(disk.IsRemovable);
        Assert.Equal("/dev/disk/by-id/usb-Big_Reader-0:0", disk.Id);

        var refused = DiskSafety.CheckWrite(disk, Auth(disk, large: false));
        Assert.Equal("This disk is larger than 512 GB and was not confirmed.", refused.Reason);

        var allowed = DiskSafety.CheckWrite(disk, Auth(disk, large: true));
        Assert.True(allowed.Allowed);
    }

    [Fact]
    public void Optical_ram_zram_dm_md_and_mmc_boot_areas_are_not_listed()
    {
        string[] absent =
        [
            "/dev/ram0",
            "/dev/zram0",
            "/dev/dm-0",
            "/dev/md0",
            "/dev/sr0",
            "/dev/sde",
            "/dev/mmcblk0boot0",
            "/dev/mmcblk0rpmb",
            "/dev/mmcblk1"
        ];

        IReadOnlyList<DiskInfo> listed = Listed();
        foreach (string id in absent)
        {
            Assert.DoesNotContain(listed, d => d.Id == id);
        }

        // eMMC is described, then refused. It is not a card.
        DiskInfo emmc = One(All(), d => d.Id == "/dev/mmcblk1");
        Assert.False(emmc.IsRemovable);
        Assert.True(emmc.IsFixed);
    }

    [Fact]
    public void Partition_names_map_back_to_the_whole_disk()
    {
        Assert.Equal("sda", LinuxBlockCatalog.DiskOf("sda"));
        Assert.Equal("sda", LinuxBlockCatalog.DiskOf("sda12"));
        Assert.Equal("nvme0n1", LinuxBlockCatalog.DiskOf("nvme0n1"));
        Assert.Equal("nvme0n1", LinuxBlockCatalog.DiskOf("nvme0n1p2"));
        Assert.Equal("nvme0n10", LinuxBlockCatalog.DiskOf("nvme0n10"));
        Assert.NotEqual("nvme0n1", LinuxBlockCatalog.DiskOf("nvme0n10"));
        Assert.Equal("mmcblk0", LinuxBlockCatalog.DiskOf("mmcblk0"));
        Assert.Equal("mmcblk0", LinuxBlockCatalog.DiskOf("mmcblk0p1"));
        Assert.Null(LinuxBlockCatalog.DiskOf("mmcblk0boot0"));
        Assert.Null(LinuxBlockCatalog.DiskOf("mmcblk0rpmb"));
        Assert.Equal("vdc", LinuxBlockCatalog.DiskOf("vdc"));
        Assert.Equal("xvda", LinuxBlockCatalog.DiskOf("xvda2"));
        Assert.Null(LinuxBlockCatalog.DiskOf("dm-0"));
        Assert.Null(LinuxBlockCatalog.DiskOf("zram1"));
        Assert.Null(LinuxBlockCatalog.DiskOf("md127"));
        Assert.Null(LinuxBlockCatalog.DiskOf("sr0"));
    }

    [Fact]
    public void A_write_recheck_refuses_a_disk_whose_size_changed()
    {
        DiskInfo disk = One(Listed(), d => d.Name == "Generic Flash Reader");
        var swapped = new DiskInfo
        {
            Id = disk.Id,
            Name = disk.Name,
            SizeBytes = disk.SizeBytes + 512,
            IsRemovable = true,
            IsSystemDisk = false,
            IsFixed = false
        };

        var ex = Assert.Throws<DiskSafetyException>(() =>
            LinuxBlockCatalog.RequireCurrent(Listed(), swapped, Auth(swapped, large: false)));
        Assert.Equal("The disk size changed. Refresh the list and confirm the card again.", ex.Message);

        DiskInfo current = LinuxBlockCatalog.RequireCurrent(Listed(), disk, Auth(disk, large: false));
        Assert.Equal(disk.Id, current.Id);
        Assert.Equal(disk.SizeBytes, current.SizeBytes);
    }

    [Fact]
    public void A_disk_that_is_no_longer_listed_cannot_be_opened()
    {
        DiskInfo nvme = One(All(), d => d.Id == "/dev/nvme0n1");
        var ex = Assert.Throws<DiskSafetyException>(() =>
            LinuxBlockCatalog.RequireCurrent(Listed(), nvme, Auth(nvme, large: false)));
        Assert.Equal("Opening the disk. This disk is not removable.", ex.Message);
    }

    [Fact]
    public void Mounts_on_the_card_are_found_and_the_longest_path_is_first()
    {
        IReadOnlyList<MountedVolume> mounts = LinuxBlockCatalog.MountsOnDisk(Mounts(), "sda");

        Assert.Equal(2, mounts.Count);
        Assert.Equal("/media/card/boot/files", mounts[0].MountPoint);
        Assert.Equal("/dev/sda1", mounts[0].Source);
        Assert.Equal("/media/card slot", mounts[1].MountPoint);

        IReadOnlyList<MountedVolume> system = LinuxBlockCatalog.MountsOnDisk(Mounts(), "nvme0n1");
        Assert.Contains(system, m => m.MountPoint == "/");
        Assert.Empty(LinuxBlockCatalog.MountsOnDisk(Mounts(), "loop0"));
    }

    [Fact]
    public void The_backend_lists_the_same_disks_as_the_catalog()
    {
        string mountsFile = Path.Combine(_root, "mounts");
        File.WriteAllText(mountsFile, Mounts());
        var backend = new LinuxDiskBackend(_block, mountsFile, _byId);

        IReadOnlyList<DiskInfo> fromBackend = backend.ListDisks();
        IReadOnlyList<DiskInfo> fromCatalog = Listed();

        Assert.Equal(fromCatalog.Select(d => d.Id), fromBackend.Select(d => d.Id));
        Assert.True(backend.IsSupported);
    }

    [Fact]
    public void The_running_systems_root_disk_is_not_offered()
    {
        if (!File.Exists("/proc/mounts") || !Directory.Exists("/sys/block"))
        {
            return;
        }

        string mounts = File.ReadAllText("/proc/mounts");
        IReadOnlyList<DiskInfo> all = LinuxBlockCatalog.ReadAll("/sys/block", mounts, "/dev/disk/by-id");
        IReadOnlyList<DiskInfo> listed = LinuxBlockCatalog.ListRemovable("/sys/block", mounts, "/dev/disk/by-id");

        Assert.Contains(all, disk => disk.IsSystemDisk);
        Assert.DoesNotContain(listed, disk => disk.IsSystemDisk);
        foreach (DiskInfo disk in listed)
        {
            Assert.True(DiskSafety.CheckList(disk).Allowed);
        }
    }

    private IReadOnlyList<DiskInfo> Listed()
    {
        return LinuxBlockCatalog.ListRemovable(_block, Mounts(), _byId);
    }

    private IReadOnlyList<DiskInfo> All()
    {
        return LinuxBlockCatalog.ReadAll(_block, Mounts(), _byId);
    }

    private static string Mounts()
    {
        return """
            /dev/nvme0n1p2 / ext4 rw,relatime 0 0
            /dev/sdd1 /boot ext4 rw,relatime 0 0
            /dev/mmcblk2p1 /home ext4 rw,relatime 0 0
            /dev/sda1 /media/card\040slot vfat rw,relatime 0 0
            /dev/sda1 /media/card/boot/files vfat rw,relatime 0 0
            tmpfs /run tmpfs rw 0 0
            """;
    }

    private void AddUsb(
        string name,
        long bytes,
        string removable,
        string usbBus,
        string vendor,
        string model,
        string? byId)
    {
        string chain = "pci0000:00/0000:00:14.0/" + usbBus + "/1-1/1-1:1.0/host0/target0:0:0/0:0:0:0";
        string deviceDir = AddLinked(name, bytes, removable, chain);
        File.WriteAllText(Path.Combine(deviceDir, "vendor"), vendor + "\n");
        File.WriteAllText(Path.Combine(deviceDir, "model"), model + "\n");
        File.WriteAllText(Path.Combine(deviceDir, "modalias"), "usb:v058Fp1234d0100\n");
        if (byId is not null)
        {
            File.CreateSymbolicLink(Path.Combine(_byId, byId), "../../" + name);
        }
    }

    /// <summary>
    /// A USB reader with no modalias file. usb is only a directory name in
    /// <paramref name="chain"/>, so the catalog has to walk the real parents.
    /// </summary>
    private void AddReader(string chain, string name, long bytes, string model)
    {
        string deviceDir = AddLinked(name, bytes, "1", chain);
        File.WriteAllText(Path.Combine(deviceDir, "model"), model + "\n");
        File.WriteAllText(Path.Combine(deviceDir, "type"), "0\n");
    }

    private void AddMmc(string name, long bytes, string removable, string type, string cardName)
    {
        // Built-in slot. The chain has no usb directory. removable is often 0.
        string chain = "platform/soc/mmc_host/" + name + "/" + name + ":0001";
        string deviceDir = AddLinked(name, bytes, removable, chain);
        File.WriteAllText(Path.Combine(deviceDir, "type"), type + "\n");
        File.WriteAllText(Path.Combine(deviceDir, "name"), cardName + "\n");
    }

    private void AddPlain(string name, long bytes, string removable, string? model)
    {
        // The system disk. No usb directory, and the type is not SD.
        string chain = "pci0000:00/0000:00:1c.0/nvme/" + name;
        string deviceDir = AddLinked(name, bytes, removable, chain);
        if (model is not null)
        {
            File.WriteAllText(Path.Combine(deviceDir, "model"), model + "\n");
        }
    }

    /// <summary>
    /// sys/block/name -> ../devices/chain/block/name, and device -> ../../../id
    /// where id is the last directory of the chain. Returns that device directory.
    /// </summary>
    private string AddLinked(string name, long bytes, string removable, string chain)
    {
        string deviceDir = Path.Combine(_root, "sys", "devices", chain);
        string real = Path.Combine(deviceDir, "block", name);
        Directory.CreateDirectory(real);
        File.WriteAllText(Path.Combine(real, "removable"), removable + "\n");
        File.WriteAllText(Path.Combine(real, "size"), (bytes / 512).ToString() + "\n");

        string parent = chain.Split('/')[^1];
        File.CreateSymbolicLink(Path.Combine(real, "device"), "../../../" + parent);
        File.CreateSymbolicLink(Path.Combine(_block, name), "../devices/" + chain + "/block/" + name);
        return deviceDir;
    }

    private static DiskInfo One(IReadOnlyList<DiskInfo> disks, Func<DiskInfo, bool> match)
    {
        foreach (DiskInfo disk in disks)
        {
            if (match(disk))
            {
                return disk;
            }
        }

        throw new InvalidOperationException("The disk was not in the list.");
    }

    private static WriteAuthorization Auth(DiskInfo disk, bool large)
    {
        return new WriteAuthorization
        {
            DiskId = disk.Id,
            TypedName = DiskSafety.ConfirmPhrase,
            LargeDiskConfirmed = large
        };
    }
}
