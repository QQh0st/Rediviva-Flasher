// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Security.Cryptography;

namespace RedivivaFlasher.Core.Imaging;

/// <summary>SHA-256 as lowercase hex, the same form sha256sum prints.</summary>
public static class Hashing
{
    public static string Sha256(ReadOnlySpan<byte> data)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(data);
        return ToHex(hash);
    }

    public static string ToHex(byte[] hash)
    {
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
