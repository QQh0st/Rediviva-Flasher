// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// Reads a bootloader out of a file the user pointed at. A .img.gz is an image.
/// Anything else is the bootloader file itself, such as H700_DDR3_u-boot-sunxi-with-spl.bin.
/// </summary>
public static class ImageBootloader
{
    /// <summary>
    /// DDR3 or DDR4 when the file name says one of them. Null when it says
    /// neither or both. The name is a hint, not a signature.
    /// </summary>
    public static MemoryKind? KindFromFileName(string path)
    {
        string name = Path.GetFileName(path);
        bool ddr3 = name.Contains("DDR3", StringComparison.OrdinalIgnoreCase);
        bool ddr4 = name.Contains("DDR4", StringComparison.OrdinalIgnoreCase);
        if (ddr3 == ddr4)
        {
            return null;
        }

        return ddr3 ? MemoryKind.Ddr3 : MemoryKind.Ddr4;
    }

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
