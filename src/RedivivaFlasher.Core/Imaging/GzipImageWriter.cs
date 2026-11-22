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
/// </summary>
public static class GzipImageWriter
{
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
        if (target.CanSeek)
        {
            target.Position = 0;
        }

        using var gzip = new GZipStream(gzipSource, CompressionMode.Decompress, leaveOpen: true);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        var buffer = new byte[1024 * 1024];
        long total = 0;
        while (true)
        {
            int read = gzip.Read(buffer, 0, buffer.Length);
            if (read == 0)
            {
                break;
            }

            target.Write(buffer, 0, read);
            hash.AppendData(buffer, 0, read);
            total += read;
            progress?.Report(total);
        }

        if (target.CanSeek)
        {
            target.Flush();
        }

        return new ImageWriteResult(total, Hashing.ToHex(hash.GetHashAndReset()));
    }
}
