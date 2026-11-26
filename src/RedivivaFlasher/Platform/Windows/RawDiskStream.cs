// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan
//
// Adapted from the approach in ROCKNIX ImageBurner (GPL-2.0):
// https://github.com/ROCKNIX/ImageBurner
// Services/NativeMethods.cs opens the physical drive with no write cache.
// This stream adds the sector alignment that flag requires, so the rest of
// the program can write a bootloader at 8 KiB without knowing the sector size.

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RedivivaFlasher.Platform.Windows;

/// <summary>
/// A stream over a physical disk opened with FILE_FLAG_NO_BUFFERING.
/// Reads and writes are rounded out to whole sectors. The extra bytes are
/// read, modified, and written back, so a short bootloader does not tear a sector.
/// </summary>
internal sealed class RawDiskStream : Stream
{
    private readonly SafeFileHandle _handle;
    private readonly int _sectorSize;
    private readonly bool _writable;
    private long _position;
    private byte[]? _alignedStorage;
    private GCHandle _alignedPin;
    private IntPtr _aligned;
    private int _alignedCapacity;

    public RawDiskStream(SafeFileHandle handle, int sectorSize, long length, bool writable)
    {
        if (sectorSize <= 0 || (sectorSize & (sectorSize - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sectorSize), "The sector size is not a power of two.");
        }

        _handle = handle;
        _sectorSize = sectorSize;
        _writable = writable;
        Length = length;
    }

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => _writable;

    public override long Length { get; }

    public override long Position
    {
        get => _position;
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _position = value;
        }
    }

    public override void Flush()
    {
        // FlushFileBuffers needs a writable handle. On a read-only open it
        // returns Windows error 5, which was reported while only reading the card.
        if (!_writable)
        {
            return;
        }

        if (!NativeMethods.FlushFileBuffers(_handle))
        {
            throw Win32("Could not flush the disk.");
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        if (_position >= Length)
        {
            return 0;
        }

        int count = (int)Math.Min(buffer.Length, Length - _position);
        if (count == 0)
        {
            return 0;
        }

        ReadSectors(_position, buffer[..count]);
        _position += count;
        return count;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        EnsureWritable();
        if (count == 0)
        {
            return;
        }

        if (_position > Length || count > Length - _position)
        {
            throw new IOException("The write would run past the end of the disk.");
        }

        // A full-sector range is written straight through. Reading it back first
        // would cut the card's throughput in half, which is what a 1 MB
        // read-modify-write was doing.
        if (_position % _sectorSize == 0 && count % _sectorSize == 0)
        {
            WriteAligned(_position, buffer, offset, count);
        }
        else
        {
            WriteSectors(_position, buffer.AsSpan(offset, count));
        }

        _position += count;
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        EnsureWritable();
        if (buffer.Length == 0)
        {
            return;
        }

        if (_position > Length || buffer.Length > Length - _position)
        {
            throw new IOException("The write would run past the end of the disk.");
        }

        WriteSectors(_position, buffer);
        _position += buffer.Length;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        long next = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => Length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };

        Position = next;
        return _position;
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException("The disk size cannot be changed.");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _alignedPin.IsAllocated)
        {
            _alignedPin.Free();
        }

        // The session owns the handle. It unlocks volumes and asks Windows
        // to re-read the partition table before it closes the handle.
        base.Dispose(disposing);
    }

    private void EnsureWritable()
    {
        if (!_writable)
        {
            throw new IOException("Writing the disk. This handle was opened for reading.");
        }
    }

    private void WriteAligned(long offset, byte[] buffer, int bufferOffset, int count)
    {
        IntPtr destination = Rent(count);
        Marshal.Copy(buffer, bufferOffset, destination, count);
        MoveTo(offset);
        WriteExact(destination, count);
    }

    private IntPtr Rent(int count)
    {
        if (_alignedStorage is not null && _alignedCapacity >= count)
        {
            return _aligned;
        }

        if (_alignedPin.IsAllocated)
        {
            _alignedPin.Free();
        }

        _alignedStorage = new byte[count + _sectorSize];
        _alignedPin = GCHandle.Alloc(_alignedStorage, GCHandleType.Pinned);
        long address = _alignedPin.AddrOfPinnedObject().ToInt64();
        int delta = (int)((_sectorSize - (address % _sectorSize)) % _sectorSize);
        _aligned = _alignedPin.AddrOfPinnedObject() + delta;
        _alignedCapacity = count;
        return _aligned;
    }

    private void ReadSectors(long offset, Span<byte> destination)
    {
        // Copy into an array first. A lambda cannot capture a Span.
        var copy = new byte[destination.Length];
        WithCoveringSectors(offset, copy.Length, (aligned, lead) =>
        {
            Marshal.Copy(aligned + lead, copy, 0, copy.Length);
        });
        copy.CopyTo(destination);
    }

    private void WriteSectors(long offset, ReadOnlySpan<byte> source)
    {
        var copy = source.ToArray();
        WithCoveringSectors(offset, copy.Length, (aligned, lead) =>
        {
            Marshal.Copy(copy, 0, aligned + lead, copy.Length);
            MoveTo(offset / _sectorSize * _sectorSize);
            WriteExact(aligned, CoveredBytes(lead, copy.Length));
        });
    }

    /// <summary>
    /// Reads the whole sectors that cover a range, then runs <paramref name="use"/>.
    /// The native buffer is aligned because FILE_FLAG_NO_BUFFERING rejects an ordinary array.
    /// </summary>
    private void WithCoveringSectors(long offset, int count, Action<IntPtr, int> use)
    {
        long start = offset / _sectorSize * _sectorSize;
        int lead = (int)(offset - start);
        int bytes = CoveredBytes(lead, count);
        if (start > Length || bytes > Length - start)
        {
            throw new IOException("The disk ended in the middle of a sector.");
        }

        // Extra room so the aligned pointer can start inside this array.
        var pinned = new byte[bytes + _sectorSize];
        var pin = GCHandle.Alloc(pinned, GCHandleType.Pinned);
        try
        {
            long address = pin.AddrOfPinnedObject().ToInt64();
            int delta = (int)((_sectorSize - (address % _sectorSize)) % _sectorSize);
            IntPtr aligned = pin.AddrOfPinnedObject() + delta;

            MoveTo(start);
            ReadExact(aligned, bytes);
            use(aligned, lead);
        }
        finally
        {
            pin.Free();
        }
    }

    private int CoveredBytes(int lead, int count)
    {
        int covered = lead + count;
        return ((covered + _sectorSize - 1) / _sectorSize) * _sectorSize;
    }

    private void MoveTo(long offset)
    {
        if (!NativeMethods.SetFilePointerEx(_handle, offset, IntPtr.Zero, NativeMethods.FileBegin))
        {
            throw Win32("Could not move to a position on the disk.");
        }
    }

    private void ReadExact(IntPtr buffer, int count)
    {
        int done = 0;
        while (done < count)
        {
            if (!NativeMethods.ReadFile(_handle, buffer + done, count - done, out int read, IntPtr.Zero) || read == 0)
            {
                throw Win32("Could not read the disk.");
            }

            done += read;
        }
    }

    private void WriteExact(IntPtr buffer, int count)
    {
        int done = 0;
        while (done < count)
        {
            if (!NativeMethods.WriteFile(_handle, buffer + done, count - done, out int wrote, IntPtr.Zero) || wrote == 0)
            {
                throw Win32("Could not write the disk.");
            }

            done += wrote;
        }
    }

    private static IOException Win32(string message)
    {
        int code = Marshal.GetLastWin32Error();
        return new IOException($"{message} Windows error {code}.");
    }
}
