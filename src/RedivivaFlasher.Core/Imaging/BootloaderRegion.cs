// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// A known bootloader file. Detection matches the bytes at 8 KiB against these.
/// <see cref="Name"/> is the label shown to the user, such as "DDR3" or "DDR4".
/// </summary>
public sealed class BootloaderReference
{
    public BootloaderReference(string name, byte[] bytes)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A bootloader reference needs a name.", nameof(name));
        }

        if (bytes is null || bytes.Length == 0)
        {
            throw new ArgumentException("A bootloader reference is empty.", nameof(bytes));
        }

        Name = name;
        Bytes = bytes;
        Sha256 = Hashing.Sha256(bytes);
    }

    public string Name { get; }

    public byte[] Bytes { get; }

    public string Sha256 { get; }
}

/// <summary>
/// The bootloader lives at offset 8 KiB and stops before the FAT partition at 16 MiB.
/// The image build fills that gap with zeros, then writes the bootloader file over
/// the start of it. Trailing zeros are therefore padding, not part of the file.
/// A bootloader file that itself ends in 0x00 would be trimmed short. Matching a
/// user-supplied .bin compares the full file length and does not trim.
/// </summary>
public static class BootloaderRegion
{
    private static int GapLength => ImageLayout.FatPartitionOffset - ImageLayout.BootloaderOffset;

    /// <summary>
    /// The bootloader at 8 KiB inside a .img.gz. Decompression stops at the FAT
    /// partition, so a 2 GiB image is not read in full.
    /// </summary>
    public static byte[] ReadTrimmedFromGzip(Stream gzipSource)
    {
        using var gzip = new System.IO.Compression.GZipStream(
            gzipSource,
            System.IO.Compression.CompressionMode.Decompress,
            leaveOpen: true);

        // The gap is zero-filled in a real image. Padding a short read with
        // zeros matches that, and the trim below drops the padding.
        var prefix = new byte[ImageLayout.FatPartitionOffset];
        int filled = 0;
        while (filled < prefix.Length)
        {
            int read = gzip.Read(prefix, filled, prefix.Length - filled);
            if (read == 0)
            {
                break;
            }

            filled += read;
        }

        if (filled <= ImageLayout.BootloaderOffset)
        {
            throw new InvalidDataException("This image has no bootloader at 8 KiB.");
        }

        using var memory = new MemoryStream(prefix, writable: false);
        return ReadTrimmed(memory);
    }

    /// <summary>Bytes from 8 KiB up to the FAT partition, with trailing 0x00 removed.</summary>
    public static byte[] ReadTrimmed(Stream disk)
    {
        var gap = ReadGap(disk);
        int end = gap.Length;
        while (end > 0 && gap[end - 1] == 0)
        {
            end--;
        }

        if (end == gap.Length)
        {
            return gap;
        }

        var trimmed = new byte[end];
        gap.AsSpan(0, end).CopyTo(trimmed);
        return trimmed;
    }

    /// <summary>
    /// Writes <paramref name="bootloader"/> at 8 KiB. When the previous bootloader
    /// was longer, the leftover tail is zeroed so the two files are not mixed.
    /// Nothing is written at or past the FAT partition.
    /// </summary>
    public static void Write(Stream disk, ReadOnlySpan<byte> bootloader)
    {
        if (bootloader.Length == 0)
        {
            throw new ArgumentException("The bootloader is empty.", nameof(bootloader));
        }

        if (bootloader.Length > GapLength)
        {
            throw new CardException(
                CardProblem.BootloaderTooLarge,
                "The bootloader would overlap the FAT partition. Nothing was written.");
        }

        int previousLength = ReadTrimmed(disk).Length;

        disk.Position = ImageLayout.BootloaderOffset;
        disk.Write(bootloader);

        if (previousLength > bootloader.Length)
        {
            var zeros = new byte[previousLength - bootloader.Length];
            disk.Write(zeros);
        }
    }

    /// <summary>
    /// Hash-matches the bytes at 8 KiB. Each candidate is read as whole 512-byte
    /// sectors and then cut to that file's length, so a file that ends in 0x00
    /// still matches and the sector tail is not part of the hash. The longest
    /// reference that matches wins. When nothing matches, the hash is of the
    /// zero-trimmed gap.
    /// </summary>
    public static BootloaderMatch Identify(Stream disk, IReadOnlyList<BootloaderReference> references)
    {
        BootloaderReference? found = null;
        foreach (var reference in references)
        {
            if (reference.Bytes.Length > GapLength)
            {
                continue;
            }

            var onDisk = ReadInstalled(disk, reference.Bytes.Length);
            if (!onDisk.AsSpan().SequenceEqual(reference.Bytes))
            {
                continue;
            }

            if (found is null || reference.Bytes.Length > found.Bytes.Length)
            {
                found = reference;
            }
        }

        if (found is not null)
        {
            return new BootloaderMatch(found.Name, found.Sha256, true);
        }

        var trimmed = ReadTrimmed(disk);
        return new BootloaderMatch(null, Hashing.Sha256(trimmed), false);
    }

    /// <summary>
    /// The installed bootloader at 8 KiB, exactly <paramref name="length"/> bytes.
    /// The disk read is whole 512-byte sectors. Bytes past <paramref name="length"/>
    /// in the last sector are padding and are dropped. 0x00 bytes inside the
    /// file are kept.
    /// </summary>
    public static byte[] ReadInstalled(Stream disk, int length)
    {
        if (length <= 0 || length > GapLength)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        const int sector = 512;
        long start = ImageLayout.BootloaderOffset;
        long alignedEnd = (start + length + sector - 1) / sector * sector;
        int count = (int)(alignedEnd - start);
        var sectors = StreamBytes.ReadExactly(disk, start, count);
        var exact = new byte[length];
        sectors.AsSpan(0, length).CopyTo(exact);
        return exact;
    }

    private static byte[] ReadGap(Stream disk)
    {
        return StreamBytes.ReadExactly(disk, ImageLayout.BootloaderOffset, GapLength);
    }
}

/// <summary>Which known bootloader is at 8 KiB, or an unmatched hash.</summary>
public readonly record struct BootloaderMatch(string? Name, string Sha256, bool Matched);
