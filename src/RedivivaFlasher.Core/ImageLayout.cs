// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core;

/// <summary>
/// Fixed locations in a Rediviva card image. The numbers come from the
/// image build: the bootloader is written at 8 KiB, and the FAT partition
/// starts at sector 32768.
/// </summary>
public static class ImageLayout
{
    /// <summary>Byte offset of the bootloader. This is <c>dd bs=1K seek=8</c>.</summary>
    public const int BootloaderOffset = 8 * 1024;

    /// <summary>Byte offset of the FAT boot partition. Sector 32768 times 512 bytes is 16 MiB.</summary>
    public const int FatPartitionOffset = 32768 * 512;

    /// <summary>Volume label of the FAT boot partition. The firmware writes this in uppercase.</summary>
    public const string BootPartitionLabel = "REDIVIVA";

    /// <summary>Path of the boot entry on the FAT partition. extlinux keywords are matched later without caring about letter case.</summary>
    public const string ExtlinuxPath = "extlinux/extlinux.conf";

    /// <summary>File U-Boot loads. A fresh card does not boot until this file exists.</summary>
    public const string DtbImagePath = "dtb.img";

    /// <summary>Directory of the per-model device trees on the FAT partition.</summary>
    public const string DeviceTreeDirectory = "device_trees";

    /// <summary>
    /// Directory of the bootloader files on the FAT partition. The image ships
    /// both, and the flasher copies the one the wizard picked to offset 8 KiB.
    /// </summary>
    public const string BootloaderDirectory = "bootloader";

    /// <summary>
    /// The DDR3-only overlay line, without the leading spaces the image build writes.
    /// The keyword is uppercase in the built file.
    /// </summary>
    public const string Ddr3OverlayLine = "FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo";

    /// <summary>
    /// DDR3 bootloader stored on the FAT partition of the published image.
    /// The image is a DDR4 build. The flasher copies this file to 8 KiB when
    /// the handheld is DDR3. The on-device updater looks for the same name.
    /// </summary>
    public const string Ddr3BootloaderFileName = "H700_DDR3_u-boot-sunxi-with-spl.bin";

    /// <summary>
    /// DDR4 bootloader. The published image writes this file at 8 KiB and
    /// also stores a copy on the FAT partition.
    /// </summary>
    public const string Ddr4BootloaderFileName = "H700_DDR4_u-boot-sunxi-with-spl.bin";

    /// <summary>
    /// A disk larger than this needs a second confirmation. 512 GB is decimal,
    /// because that is how card capacity is sold.
    /// </summary>
    public const long LargeDiskBytes = 512L * 1000 * 1000 * 1000;
}
