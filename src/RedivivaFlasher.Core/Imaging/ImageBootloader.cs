// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// Reads a bootloader out of a file the user pointed at. A .img.gz is an image.
/// The bytes returned from an image are the bootloader at 8 KiB, which in the
/// published image is the DDR4 bootloader. Anything else is the bootloader file
/// itself, such as H700_DDR3_u-boot-sunxi-with-spl.bin.
/// </summary>
public static class ImageBootloader
{
    /// <summary>
    /// The one published image is a DDR4 build. The wizard's memory choice
    /// does not select a different image file.
    /// </summary>
    public const MemoryKind PublishedImageKind = MemoryKind.Ddr4;

    public static string KindName(MemoryKind kind) => kind switch
    {
        MemoryKind.Ddr3 => "DDR3",
        MemoryKind.Ddr4 => "DDR4",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unhandled memory kind."),
    };

    /// <summary>The memory name on screen. The match key stays <see cref="KindName"/>.</summary>
    public static string DisplayName(MemoryKind kind) => kind switch
    {
        MemoryKind.Ddr3 => "LPDDR3/DDR3",
        MemoryKind.Ddr4 => "DDR4",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unhandled memory kind."),
    };

    public static byte[] Read(string path)
    {
        using var stream = File.OpenRead(path);
        if (path.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            return BootloaderRegion.ReadTrimmedFromGzip(stream);
        }

        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var bytes = memory.ToArray();
        int gap = ImageLayout.FatPartitionOffset - ImageLayout.BootloaderOffset;
        if (bytes.Length == 0 || bytes.Length > gap)
        {
            throw new InvalidDataException("This file is not a bootloader.");
        }

        return bytes;
    }
}
