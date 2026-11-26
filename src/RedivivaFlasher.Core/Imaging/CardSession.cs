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

    /// <summary>
    /// Writes the bootloader, sets the overlay line for <paramref name="memory"/>,
    /// and copies <paramref name="dtbFileName"/> to dtb.img. Checks the files
    /// exist before the first change.
    /// </summary>
    public void Apply(ReadOnlyMemory<byte> bootloader, MemoryKind memory, string dtbFileName)
    {
        EnsureBootEntry();
        EnsureDeviceTree(dtbFileName);
        WriteBootloader(bootloader.Span);
        SetOverlay(memory == MemoryKind.Ddr3);
        CopyDtb(dtbFileName);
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

    public void CopyDtb(string dtbFileName)
    {
        ThrowIfDisposed();
        EnsureDeviceTree(dtbFileName);
        string source = DeviceTreePath(dtbFileName);
        var bytes = ReadFile(source);
        WriteFile(ImageLayout.DtbImagePath, bytes);
    }

    public CardState Inspect(IReadOnlyList<BootloaderReference>? references = null)
    {
        ThrowIfDisposed();
        var match = BootloaderRegion.Identify(_disk, references ?? []);

        bool overlay = false;
        if (_fat.FileExists(ToFat(ImageLayout.ExtlinuxPath)))
        {
            overlay = ExtlinuxConf.HasDdr3Overlay(ReadText(ImageLayout.ExtlinuxPath));
        }

        bool dtbMissing = !_fat.FileExists(ToFat(ImageLayout.DtbImagePath));
        string? matched = null;
        if (!dtbMissing)
        {
            matched = MatchDtb(ReadFile(ImageLayout.DtbImagePath));
        }

        return new CardState(
            match.Name,
            match.Sha256,
            match.Matched,
            overlay,
            dtbMissing,
            matched);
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

    private string? MatchDtb(byte[] dtbImage)
    {
        string wanted = Hashing.Sha256(dtbImage);
        string directory = ToFat(ImageLayout.DeviceTreeDirectory);
        if (!_fat.DirectoryExists(directory))
        {
            return null;
        }

        foreach (var path in _fat.GetFiles(directory))
        {
            var bytes = ReadFile(path);
            if (Hashing.Sha256(bytes) == wanted)
            {
                return Path.GetFileName(path.Replace('\\', '/'));
            }
        }

        return null;
    }

    private static string DeviceTreePath(string fileName)
    {
        return ImageLayout.DeviceTreeDirectory + "/" + fileName;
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
