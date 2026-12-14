// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan
//
// Sector alignment follows RawDiskStream in the Windows backend. That stream
// exists because FILE_FLAG_NO_BUFFERING rejects an ordinary buffer. O_DIRECT
// has the same rule, so a short bootloader at 8 KiB is still a read of the
// covering sectors, a change, and a write of those whole sectors.

using System.Runtime.InteropServices;

namespace RedivivaFlasher.Platform.Linux;

/// <summary>
/// A stream over a block device or a file. Reads and writes are rounded out
/// to whole sectors. The extra bytes are read, modified, and written back,
/// so the tail of a short bootloader's last sector is left as it was.
/// </summary>
internal sealed class LinuxRawStream : Stream
{
    private readonly int _fd;
    private readonly int _sectorSize;
    private readonly bool _writable;
    private readonly bool _direct;
    private long _position;
    private bool _cacheDropped;
    private byte[]? _alignedStorage;
    private GCHandle _alignedPin;
    private IntPtr _aligned;
    private int _alignedCapacity;
    private bool _disposed;

    private LinuxRawStream(int fd, int sectorSize, long length, bool writable, bool direct)
    {
        _fd = fd;
        _sectorSize = sectorSize;
        _writable = writable;
        _direct = direct;
        Length = length;
    }

    /// <summary>True when the device accepted O_DIRECT. False means buffered I/O.</summary>
    public bool UsesDirectIo => _direct;

    internal int Handle => _fd;

    public static LinuxRawStream Open(string path, bool writable, long fallbackLength)
    {
        int flags = (writable ? LinuxNative.O_Rdwr : LinuxNative.O_Rdonly) | LinuxNative.O_Cloexec;
        bool direct = true;
        int fd = LinuxNative.Open(path, flags | LinuxNative.O_Direct);
        if (fd < 0 && LinuxNative.Errno is LinuxNative.Einval or LinuxNative.Eopnotsupp or LinuxNative.Enotty)
        {
            // Some files and a few readers refuse O_DIRECT at open. Buffered
            // I/O still works. Flush drops the cache afterwards so a read-back
            // does not hash pages left over from the write.
            direct = false;
            fd = LinuxNative.Open(path, flags);
        }

        if (fd < 0)
        {
            throw LinuxNative.Io(writable ? "Opening the disk" : "Reading the card", LinuxNative.Errno);
        }

        try
        {
            int sector = ReadSectorSize(fd);
            long length = LinuxNative.DeviceSize(fd);
            if (length <= 0)
            {
                length = fallbackLength;
            }

            if (direct && !DirectProbe(fd, sector, length))
            {
                // The open accepted O_DIRECT and the first read refused it.
                // Same fallback as a refused open, above.
                LinuxNative.Close(fd);
                fd = -1;
                direct = false;
                fd = LinuxNative.Open(path, flags);
                if (fd < 0)
                {
                    throw LinuxNative.Io(writable ? "Opening the disk" : "Reading the card", LinuxNative.Errno);
                }

                sector = ReadSectorSize(fd);
                length = LinuxNative.DeviceSize(fd);
                if (length <= 0)
                {
                    length = fallbackLength;
                }
            }

            var stream = new LinuxRawStream(fd, sector, length, writable, direct);
            fd = -1;
            return stream;
        }
        finally
        {
            if (fd >= 0)
            {
                LinuxNative.Close(fd);
            }
        }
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
        // fsync on a read-only open is refused. A repair read must not call it.
        if (!_writable)
        {
            return;
        }

        if (LinuxNative.Sync(_fd) != 0)
        {
            throw LinuxNative.Io("Could not flush the disk", LinuxNative.Errno);
        }

        if (!_direct)
        {
            // Buffered fallback. The pages just written have to be forgotten
            // before ImageVerifier reads the card back, or the hash is of the
            // cache rather than the card.
            DropCache();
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

        // A read-only open never flushed. Drop whatever the kernel cached
        // when the desktop mounted the card, then read the device.
        if (!_direct && !_writable)
        {
            DropCache();
        }

        ReadSectors(_position, buffer[..count]);
        _position += count;
        return count;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        Write(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (!_writable)
        {
            throw new IOException("Writing the disk. This handle was opened for reading.");
        }

        if (buffer.Length == 0)
        {
            return;
        }

        if (_position > Length || buffer.Length > Length - _position)
        {
            throw new IOException("The write would run past the end of the disk.");
        }

        // A full-sector range is written straight through. Reading it back
        // first would cut the card's throughput in half.
        if (_position % _sectorSize == 0 && buffer.Length % _sectorSize == 0)
        {
            WriteAligned(_position, buffer);
        }
        else
        {
            WriteSectors(_position, buffer);
        }

        _position += buffer.Length;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        long next = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => Length + offset,
            _ => UnknownOrigin(origin)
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
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (disposing)
        {
            if (_alignedPin.IsAllocated)
            {
                _alignedPin.Free();
            }

            LinuxNative.Close(_fd);
        }

        base.Dispose(disposing);
    }

    private static long UnknownOrigin(SeekOrigin origin)
    {
        // SeekOrigin is a small enum. A new value should fail here, not seek.
        throw new ArgumentOutOfRangeException(nameof(origin), origin, "The seek origin is not Begin, Current, or End.");
    }

    private static int ReadSectorSize(int fd)
    {
        int size = LinuxNative.SectorSize(fd);
        if (size >= 512 && (size & (size - 1)) == 0)
        {
            return size;
        }

        // A regular file has no sector size. Cards are 512-byte sectors,
        // which is also what the bootloader math uses.
        return 512;
    }

    private static bool DirectProbe(int fd, int sector, long length)
    {
        if (length < sector)
        {
            return true;
        }

        var pinned = new byte[sector + sector];
        var pin = GCHandle.Alloc(pinned, GCHandleType.Pinned);
        try
        {
            IntPtr aligned = Align(pin, sector);
            nint n = LinuxNative.ReadAt(fd, aligned, sector, 0);
            if (n < 0 && LinuxNative.Errno is LinuxNative.Einval or LinuxNative.Eopnotsupp)
            {
                return false;
            }

            return true;
        }
        finally
        {
            pin.Free();
        }
    }

    private void DropCache()
    {
        if (_cacheDropped)
        {
            return;
        }

        _cacheDropped = true;
        LinuxNative.AdviseDontNeed(_fd, 0, 0);
        LinuxNative.TryDropBlockCache(_fd);
    }

    private void WriteAligned(long offset, ReadOnlySpan<byte> source)
    {
        IntPtr destination = Rent(source.Length);
        Marshal.Copy(source.ToArray(), 0, destination, source.Length);
        WriteExact(destination, source.Length, offset);
    }

    private void ReadSectors(long offset, Span<byte> destination)
    {
        var copy = new byte[destination.Length];
        WithCoveringSectors(offset, copy.Length, (aligned, lead, bytes) =>
        {
            Marshal.Copy(aligned + lead, copy, 0, copy.Length);
            _ = bytes;
        });
        copy.CopyTo(destination);
    }

    private void WriteSectors(long offset, ReadOnlySpan<byte> source)
    {
        var copy = source.ToArray();
        WithCoveringSectors(offset, copy.Length, (aligned, lead, bytes) =>
        {
            Marshal.Copy(copy, 0, aligned + lead, copy.Length);
            long start = offset / _sectorSize * _sectorSize;
            WriteExact(aligned, bytes, start);
        });
    }

    /// <summary>
    /// Reads the whole sectors that cover a range, then runs <paramref name="use"/>.
    /// The buffer is aligned because O_DIRECT rejects an ordinary array.
    /// </summary>
    private void WithCoveringSectors(long offset, int count, Action<IntPtr, int, int> use)
    {
        long start = offset / _sectorSize * _sectorSize;
        int lead = (int)(offset - start);
        int bytes = CoveredBytes(lead, count);
        if (start > Length || bytes > Length - start)
        {
            throw new IOException("The disk ended in the middle of a sector.");
        }

        var pinned = new byte[bytes + _sectorSize];
        var pin = GCHandle.Alloc(pinned, GCHandleType.Pinned);
        try
        {
            IntPtr aligned = Align(pin, _sectorSize);
            ReadExact(aligned, bytes, start);
            use(aligned, lead, bytes);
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
        _aligned = Align(_alignedPin, _sectorSize);
        _alignedCapacity = _alignedStorage.Length - _sectorSize;
        return _aligned;
    }

    private static IntPtr Align(GCHandle pin, int alignment)
    {
        long address = pin.AddrOfPinnedObject().ToInt64();
        int delta = (int)((alignment - (address % alignment)) % alignment);
        return pin.AddrOfPinnedObject() + delta;
    }

    private void ReadExact(IntPtr buffer, int count, long offset)
    {
        int done = 0;
        while (done < count)
        {
            nint n = LinuxNative.ReadAt(_fd, buffer + done, count - done, offset + done);
            if (n <= 0)
            {
                throw LinuxNative.Io("Could not read the disk", n < 0 ? LinuxNative.Errno : LinuxNative.Eio);
            }

            done += (int)n;
        }
    }

    private void WriteExact(IntPtr buffer, int count, long offset)
    {
        int done = 0;
        while (done < count)
        {
            nint n = LinuxNative.WriteAt(_fd, buffer + done, count - done, offset + done);
            if (n <= 0)
            {
                throw LinuxNative.Io("Could not write the disk", n < 0 ? LinuxNative.Errno : LinuxNative.Eio);
            }

            done += (int)n;
        }
    }
}
