// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// A window onto another stream. Position 0 here is <paramref name="start"/>
/// in the parent. Used so the FAT library sees the boot partition as its own disk.
/// </summary>
internal sealed class SliceStream : Stream
{
    private readonly Stream _parent;
    private readonly long _start;
    private readonly long _length;
    private long _position;

    public SliceStream(Stream parent, long start, long length)
    {
        if (!parent.CanSeek)
        {
            throw new ArgumentException("The card stream must be seekable.", nameof(parent));
        }

        if (start < 0 || length < 0 || start > parent.Length || length > parent.Length - start)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "The partition does not fit on the card.");
        }

        _parent = parent;
        _start = start;
        _length = length;
    }

    public override bool CanRead => _parent.CanRead;

    public override bool CanSeek => true;

    public override bool CanWrite => _parent.CanWrite;

    public override long Length => _length;

    public override long Position
    {
        get => _position;
        set
        {
            if (value < 0 || value > _length)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _position = value;
        }
    }

    public override void Flush()
    {
        // A read-only card must not flush the physical disk. Windows rejects
        // FlushFileBuffers on a handle opened without write access.
        if (_parent.CanWrite)
        {
            _parent.Flush();
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        int allowed = (int)Math.Min(buffer.Length, _length - _position);
        if (allowed <= 0)
        {
            return 0;
        }

        _parent.Position = _start + _position;
        int read = _parent.Read(buffer[..allowed]);
        _position += read;
        return read;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        Write(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (_position + buffer.Length > _length)
        {
            throw new IOException("The write would run past the end of the partition.");
        }

        _parent.Position = _start + _position;
        _parent.Write(buffer);
        _position += buffer.Length;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        long next = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => _length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };

        Position = next;
        return _position;
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException("The partition size is fixed by the partition table.");
    }
}
