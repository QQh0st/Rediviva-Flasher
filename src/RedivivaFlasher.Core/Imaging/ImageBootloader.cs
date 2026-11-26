// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// Reads a bootloader out of a file the user pointed at. A .img.gz is an image.
/// Anything else is the bootloader file itself, such as H700_DDR3_u-boot-sunxi-with-spl.bin.
/// </summary>
public static class ImageBootloader
{
    public static string KindName(MemoryKind kind)
    {
        return kind == MemoryKind.Ddr3 ? "DDR3" : "DDR4";
    }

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
