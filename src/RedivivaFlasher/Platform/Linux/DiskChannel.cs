// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Buffers.Binary;
using System.Text;
using RedivivaFlasher.Core.Disk;

namespace RedivivaFlasher.Platform.Linux;

/// <summary>
/// The frames on the socket between the window and the pkexec helper.
/// Every frame is a little-endian length and then that many bytes. The first
/// byte of a request is the command. The first byte of a response is the status.
/// </summary>
internal static class DiskChannel
{
    internal const int MaxPayload = 32 * 1024 * 1024;

    internal const byte Ok = 0;
    internal const byte IoError = 1;
    internal const byte SafetyError = 2;

    internal enum Op : byte
    {
        OpenRead = 1,
        OpenWrite = 2,
        Read = 3,
        Write = 4,
        Seek = 5,
        Flush = 6,
        Close = 7
    }

    internal static void Send(Stream stream, ReadOnlySpan<byte> payload)
    {
        if (payload.Length > MaxPayload)
        {
            throw new IOException("The disk helper frame is too large.");
        }

        Span<byte> header = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, payload.Length);
        stream.Write(header);
        stream.Write(payload);
        stream.Flush();
    }

    internal static byte[] Receive(Stream stream)
    {
        Span<byte> header = stackalloc byte[4];
        ReadExactly(stream, header);
        int length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length < 1 || length > MaxPayload)
        {
            throw new IOException("The disk helper sent a frame that is the wrong size.");
        }

        var payload = new byte[length];
        ReadExactly(stream, payload);
        return payload;
    }

    internal static void SendOk(Stream stream, ReadOnlySpan<byte> body)
    {
        var payload = new byte[1 + body.Length];
        payload[0] = Ok;
        body.CopyTo(payload.AsSpan(1));
        Send(stream, payload);
    }

    internal static void SendError(Stream stream, byte kind, string message)
    {
        byte[] text = Encoding.UTF8.GetBytes(message);
        var payload = new byte[1 + text.Length];
        payload[0] = kind;
        text.CopyTo(payload.AsSpan(1));
        Send(stream, payload);
    }

    /// <summary>Reads one response. A failure status becomes the matching exception.</summary>
    internal static byte[] ReadOk(Stream stream)
    {
        byte[] payload = Receive(stream);
        byte status = payload[0];
        if (status == Ok)
        {
            var body = new byte[payload.Length - 1];
            payload.AsSpan(1).CopyTo(body);
            return body;
        }

        string message = Encoding.UTF8.GetString(payload.AsSpan(1));
        if (message.Length == 0)
        {
            message = "The disk helper failed.";
        }

        if (status == SafetyError)
        {
            throw new DiskSafetyException(message);
        }

        throw new IOException(message);
    }

    internal static void WriteText(MemoryStream stream, string value)
    {
        byte[] text = Encoding.UTF8.GetBytes(value);
        WriteInt(stream, text.Length);
        stream.Write(text);
    }

    internal static void WriteInt(MemoryStream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    internal static void WriteLong(MemoryStream stream, long value)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    internal static string ReadText(ref ReadOnlySpan<byte> rest)
    {
        int length = ReadInt(ref rest);
        if (length < 0 || length > rest.Length)
        {
            throw new IOException("The disk helper sent a short frame.");
        }

        string text = Encoding.UTF8.GetString(rest[..length]);
        rest = rest[length..];
        return text;
    }

    internal static int ReadInt(ref ReadOnlySpan<byte> rest)
    {
        if (rest.Length < 4)
        {
            throw new IOException("The disk helper sent a short frame.");
        }

        int value = BinaryPrimitives.ReadInt32LittleEndian(rest);
        rest = rest[4..];
        return value;
    }

    internal static long ReadLong(ref ReadOnlySpan<byte> rest)
    {
        if (rest.Length < 8)
        {
            throw new IOException("The disk helper sent a short frame.");
        }

        long value = BinaryPrimitives.ReadInt64LittleEndian(rest);
        rest = rest[8..];
        return value;
    }

    private static void ReadExactly(Stream stream, Span<byte> buffer)
    {
        int done = 0;
        while (done < buffer.Length)
        {
            int n = stream.Read(buffer[done..]);
            if (n == 0)
            {
                throw new IOException("The disk helper closed the connection.");
            }

            done += n;
        }
    }
}
