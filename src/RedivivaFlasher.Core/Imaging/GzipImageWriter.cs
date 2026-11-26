// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;

namespace RedivivaFlasher.Core.Imaging;

/// <summary>How many uncompressed bytes were written, and their SHA-256.</summary>
public readonly record struct ImageWriteResult(long Length, string Sha256);

/// <summary>
/// Writes a .img.gz onto a target stream. The hash is of the uncompressed
/// bytes, which is what a later read-back of the card is compared to.
/// Decompression of the next chunk overlaps the write of the current one.
/// The target is flushed once, after the last chunk.
/// </summary>
public static class GzipImageWriter
{
    /// <summary>
    /// Size of each write. It is a multiple of 4096 so an unbuffered disk
    /// can take the chunk without a read-modify-write, except the short tail.
    /// </summary>
    public const int ChunkBytes = 16 * 1024 * 1024;

    /// <summary>
    /// The last four bytes of a gzip member are the uncompressed size, modulo 4 GiB.
    /// A Rediviva H700 image is about 2 GiB, so that value is the real size.
    /// Returns null when the stream cannot be seeked.
    /// </summary>
    public static long? TryReadUncompressedSize(Stream gzipSource)
    {
        if (!gzipSource.CanSeek || gzipSource.Length < 4)
        {
            return null;
        }

        var saved = gzipSource.Position;
        try
        {
            gzipSource.Position = gzipSource.Length - 4;
            Span<byte> tail = stackalloc byte[4];
            gzipSource.ReadExactly(tail);
            return BinaryPrimitives.ReadUInt32LittleEndian(tail);
        }
        finally
        {
            gzipSource.Position = saved;
        }
    }

    /// <summary>
    /// Decompress <paramref name="gzipSource"/> and write it to <paramref name="target"/>
    /// starting at position 0. The target is not truncated: a card bigger than the
    /// image keeps the bytes past the image.
    /// </summary>
    public static ImageWriteResult Write(Stream gzipSource, Stream target, IProgress<long>? progress = null)
    {
        return Write(gzipSource, target, progress, ChunkBytes);
    }

    /// <summary>
    /// Same write, with an explicit chunk size. Tests use a small chunk.
    /// The size has to be a multiple of 512.
    /// </summary>
    public static ImageWriteResult Write(Stream gzipSource, Stream target, IProgress<long>? progress, int chunkBytes)
    {
        if (chunkBytes < 512 || chunkBytes % 512 != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkBytes), "The write chunk must be a multiple of 512 bytes.");
        }

        if (target.CanSeek)
        {
            target.Position = 0;
        }

        using var gzip = new GZipStream(gzipSource, CompressionMode.Decompress, leaveOpen: true);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var current = new byte[chunkBytes];
        var standby = new byte[chunkBytes];
        long total = 0;

        int count = ReadFull(gzip, current);
        while (count > 0)
        {
            var writing = current;
            int length = count;
            // The disk write runs while the next chunk is decompressed into the other buffer.
            var pending = Task.Run(() =>
            {
                target.Write(writing, 0, length);
                hash.AppendData(writing, 0, length);
            });

            current = standby;
            standby = writing;
            int next = ReadFull(gzip, current);
            pending.GetAwaiter().GetResult();
            total += length;
            progress?.Report(total);
            count = next;
        }

        if (target.CanSeek)
        {
            target.Flush();
        }

        return new ImageWriteResult(total, Hashing.ToHex(hash.GetHashAndReset()));
    }

    /// <summary>Fill the buffer. A gzip stream may return a short read before the end.</summary>
    private static int ReadFull(Stream source, byte[] buffer)
    {
        int filled = 0;
        while (filled < buffer.Length)
        {
            int read = source.Read(buffer, filled, buffer.Length - filled);
            if (read == 0)
            {
                break;
            }

            filled += read;
        }

        return filled;
    }
}
