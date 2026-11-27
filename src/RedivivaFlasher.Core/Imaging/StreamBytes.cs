// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>Small helpers for reading a fixed slice of a seekable stream.</summary>
internal static class StreamBytes
{
    public static byte[] ReadExactly(Stream stream, long offset, int count)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        if (!stream.CanSeek)
        {
            throw new ArgumentException("The card stream must be seekable.", nameof(stream));
        }

        if (offset < 0 || offset > stream.Length || count > stream.Length - offset)
        {
            throw new EndOfStreamException("The card is shorter than the image layout requires.");
        }

        var buffer = new byte[count];
        stream.Position = offset;
        stream.ReadExactly(buffer);
        return buffer;
    }
}
