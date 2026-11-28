// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Buffers.Binary;
using System.Text;
using DiscUtils;
using DiscUtils.Fat;
using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

/// <summary>
/// Builds a tiny card image in memory. The layout matches a Rediviva image:
/// bootloader at 8 KiB, one FAT partition labeled REDIVIVA at sector 32768.
/// The partition is 8 MiB, which is enough for the files under test and much
/// smaller than a real 2 GiB image.
/// </summary>
internal static class SyntheticCard
{
    public const int FatSectors = 16384;

    public static readonly byte[] Ddr3Bootloader = BuildBootloader(0xD3, 200, "DDR3-UBOOT");
    public static readonly byte[] Ddr4Bootloader = BuildBootloader(0xD4, 80, "DDR4-UBOOT");

    public const string ProDtbName = "sun50i-h700-anbernic-rg35xx-pro.dtb";
    public const string HDtbName = "sun50i-h700-anbernic-rg35xx-h.dtb";

    public static readonly byte[] ProDtb = Encoding.ASCII.GetBytes("PRO-DTB-v1-not-a-real-tree");
    public static readonly byte[] HDtb = Encoding.ASCII.GetBytes("H-DTB-v1-different-bytes");

    public static MemoryStream Create(
        MemoryKind memory,
        bool includeDtbImage = false,
        string label = "REDIVIVA",
        uint startLba = 32768,
        bool includeBootloaders = true,
        byte[]? dtbImage = null,
        (string Name, byte[] Data)[]? deviceTrees = null)
    {
        long size = (startLba * 512L) + (FatSectors * 512L);
        var disk = new MemoryStream(new byte[size]);
        WriteMbr(disk, startLba, FatSectors);

        var bootloader = memory == MemoryKind.Ddr3 ? Ddr3Bootloader : Ddr4Bootloader;
        disk.Position = ImageLayout.BootloaderOffset;
        disk.Write(bootloader);

        // FormatPartition reads the BIOS parameter block from the start of the
        // stream, so the partition is built on its own stream and then copied
        // to sector startLba. firstSector is the hidden-sector count in that block.
        var geometry = new Geometry(64, 255, 63);
        using var partition = new MemoryStream();
        using (var fat = FatFileSystem.FormatPartition(partition, label, geometry, (int)startLba, FatSectors, 0))
        {
            fat.CreateDirectory("device_trees");
            fat.CreateDirectory("extlinux");
            if (includeBootloaders)
            {
                fat.CreateDirectory("bootloader");
                WriteFile(fat, @"bootloader\" + ImageLayout.Ddr3BootloaderFileName, Ddr3Bootloader);
                WriteFile(fat, @"bootloader\" + ImageLayout.Ddr4BootloaderFileName, Ddr4Bootloader);
            }
            var trees = deviceTrees ??
            [
                (ProDtbName, ProDtb),
                (HDtbName, HDtb)
            ];
            foreach (var tree in trees)
            {
                WriteFile(fat, @"device_trees\" + tree.Name, tree.Data);
            }

            string extlinux = """
                LABEL ROCKNIX
                  LINUX /KERNEL
                  fdt /dtb.img
                  APPEND boot=LABEL=ROCKNIX disk=LABEL=STORAGE quiet

                """;
            if (memory == MemoryKind.Ddr3)
            {
                extlinux = ExtlinuxConf.SetDdr3Overlay(extlinux.Replace("\r\n", "\n", StringComparison.Ordinal), true);
            }

            WriteFile(fat, @"extlinux\extlinux.conf", Encoding.UTF8.GetBytes(extlinux));

            if (includeDtbImage)
            {
                WriteFile(fat, "dtb.img", dtbImage ?? ProDtb);
            }
        }

        disk.Position = startLba * 512L;
        disk.Write(partition.ToArray());

        disk.Position = 0;
        return disk;
    }

    public static MemoryStream Gzip(byte[] uncompressed)
    {
        var output = new MemoryStream();
        using (var gzip = new System.IO.Compression.GZipStream(output, System.IO.Compression.CompressionLevel.SmallestSize, leaveOpen: true))
        {
            gzip.Write(uncompressed);
        }

        output.Position = 0;
        return output;
    }

    private static void WriteMbr(Stream disk, uint startLba, uint sectorCount)
    {
        var mbr = new byte[512];
        mbr[446] = 0x80;
        mbr[450] = 0x0C;
        BinaryPrimitives.WriteUInt32LittleEndian(mbr.AsSpan(454), startLba);
        BinaryPrimitives.WriteUInt32LittleEndian(mbr.AsSpan(458), sectorCount);
        mbr[510] = 0x55;
        mbr[511] = 0xAA;
        disk.Position = 0;
        disk.Write(mbr);
    }

    private static void WriteFile(FatFileSystem fat, string path, byte[] data)
    {
        using var stream = fat.OpenFile(path, FileMode.Create, FileAccess.ReadWrite);
        stream.Write(data);
    }

    private static byte[] BuildBootloader(byte fill, int length, string marker)
    {
        var bytes = new byte[length];
        Array.Fill(bytes, fill);
        var markerBytes = Encoding.ASCII.GetBytes(marker);
        markerBytes.CopyTo(bytes, 0);
        bytes[^1] = 0x5A;
        return bytes;
    }
}
