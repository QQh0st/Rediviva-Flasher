// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Security.Cryptography;

namespace RedivivaFlasher.Core.Imaging;

/// <summary>Result of comparing the start of a card with the image that was written.</summary>
public readonly record struct VerifyResult(bool Matches, string ActualSha256);

/// <summary>
/// Reads the card back and hashes the same number of bytes the image contained.
/// Bytes past the image are not part of the check. Apply runs after this, and
/// it changes dtb.img, so a later whole-card hash will differ. That is expected.
/// </summary>
public static class ImageVerifier
{
    public static VerifyResult Verify(Stream disk, long length, string expectedSha256)
    {
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        if (disk.CanSeek)
        {
            disk.Position = 0;
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[1024 * 1024];
        long remaining = length;
        while (remaining > 0)
        {
            int want = (int)Math.Min(buffer.Length, remaining);
            int read = disk.Read(buffer, 0, want);
            if (read == 0)
            {
                // The card ended before the image did. Hash what was there so the
                // caller can show it, and report that it does not match.
                return new VerifyResult(false, Hashing.ToHex(hash.GetHashAndReset()));
            }

            hash.AppendData(buffer, 0, read);
            remaining -= read;
        }

        string actual = Hashing.ToHex(hash.GetHashAndReset());
        bool matches = string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase);
        return new VerifyResult(matches, actual);
    }
}
