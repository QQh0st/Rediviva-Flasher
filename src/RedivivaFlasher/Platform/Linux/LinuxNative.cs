// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Runtime.InteropServices;

namespace RedivivaFlasher.Platform.Linux;

/// <summary>
/// The libc calls the raw disk stream uses. The ioctl numbers are the Linux
/// x86_64 values of BLKSSZGET, BLKGETSIZE64, BLKFLSBUF, and BLKRRPART.
/// This program is published for linux-x64 only, so the numbers are written out.
/// </summary>
internal static class LinuxNative
{
    internal const int Eintr = 4;
    internal const int Enoent = 2;
    internal const int Eio = 5;
    internal const int Eacces = 13;
    internal const int Ebusy = 16;
    internal const int Enotty = 25;
    internal const int Einval = 22;
    internal const int Eopnotsupp = 95;

    internal const int O_Rdonly = 0;
    internal const int O_Rdwr = 2;
    internal const int O_Cloexec = 0x80000;

    /// <summary>Octal 00040000. linux/x86_64. Not the same number on every architecture.</summary>
    internal const int O_Direct = 0x4000;

    internal const nuint Blkrrpart = 0x125F;
    internal const nuint Blkflsbuf = 0x1261;
    internal const nuint Blksszget = 0x1268;
    internal const nuint Blkgetsize64 = 0x80081272;

    internal const int PosixFadvDontneed = 4;

    internal static int Errno => Marshal.GetLastWin32Error();

    /// <summary>Effective user id. A pkexec helper is 0. The window is the normal user.</summary>
    internal static uint CurrentUserId()
    {
        return geteuid();
    }

    /// <summary>
    /// Makes a directory owner-only (mode 0700). The helper socket lives here.
    /// Root can still enter it, which is how pkexec connects.
    /// </summary>
    internal static void MakePrivate(string path)
    {
        if (chmod(path, 0x1C0) != 0)
        {
            throw Io("Preparing the helper socket", Errno);
        }
    }

    /// <summary>
    /// uid from SO_PEERCRED. The managed socket API rejects that option, so
    /// this calls getsockopt. SOL_SOCKET is 1 and SO_PEERCRED is 17 on Linux.
    /// </summary>
    internal static uint PeerUserId(int fd)
    {
        var buffer = new byte[12];
        int length = buffer.Length;
        int rc = getsockopt(fd, 1, 17, buffer, ref length);
        if (rc != 0 || length < 12)
        {
            throw Io("Seeing who connected to the helper", Errno);
        }

        return System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(4));
    }

    internal static int Open(string path, int flags)
    {
        while (true)
        {
            int fd = open(path, flags);
            if (fd >= 0 || Errno != Eintr)
            {
                return fd;
            }
        }
    }

    internal static void Close(int fd)
    {
        if (fd < 0)
        {
            return;
        }

        while (close(fd) < 0 && Errno == Eintr)
        {
        }
    }

    internal static nint ReadAt(int fd, IntPtr buffer, int count, long offset)
    {
        while (true)
        {
            nint n = pread(fd, buffer, (nuint)count, offset);
            if (n >= 0 || Errno != Eintr)
            {
                return n;
            }
        }
    }

    internal static nint WriteAt(int fd, IntPtr buffer, int count, long offset)
    {
        while (true)
        {
            nint n = pwrite(fd, buffer, (nuint)count, offset);
            if (n >= 0 || Errno != Eintr)
            {
                return n;
            }
        }
    }

    internal static int Sync(int fd)
    {
        while (true)
        {
            int rc = fsync(fd);
            if (rc == 0 || Errno != Eintr)
            {
                return rc;
            }
        }
    }

    internal static int SectorSize(int fd)
    {
        IntPtr buffer = Marshal.AllocHGlobal(4);
        try
        {
            Marshal.WriteInt32(buffer, 0);
            if (Ioctl(fd, Blksszget, buffer) < 0)
            {
                return -1;
            }

            return Marshal.ReadInt32(buffer);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>Size in bytes, or -1 when this is not a block device.</summary>
    internal static long DeviceSize(int fd)
    {
        IntPtr buffer = Marshal.AllocHGlobal(8);
        try
        {
            Marshal.WriteInt64(buffer, 0);
            if (Ioctl(fd, Blkgetsize64, buffer) < 0)
            {
                return -1;
            }

            return Marshal.ReadInt64(buffer);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>
    /// Asks the kernel to drop its cached pages for a block device. A regular
    /// file returns an error, which the caller ignores. Root is required.
    /// </summary>
    internal static void TryDropBlockCache(int fd)
    {
        _ = Ioctl(fd, Blkflsbuf, IntPtr.Zero);
    }

    /// <summary>
    /// Asks the kernel to re-read the partition table. Failure is ignored:
    /// the bytes are already on the card, and a busy table should not turn
    /// a finished write into an error.
    /// </summary>
    internal static void TryRereadPartitions(int fd)
    {
        _ = Ioctl(fd, Blkrrpart, IntPtr.Zero);
    }

    internal static void AdviseDontNeed(int fd, long offset, long length)
    {
        _ = posix_fadvise(fd, offset, length, PosixFadvDontneed);
    }

    internal static IOException Io(string step, int errno)
    {
        string detail = errno switch
        {
            Eacces => "Permission was denied. The disk step has to run as root.",
            Ebusy => "The device is busy.",
            Enoent => "The device is gone.",
            Eio => "The device reported an I/O error.",
            _ => "Linux error " + errno + "."
        };
        return new IOException(step + ". " + detail);
    }

    private static int Ioctl(int fd, nuint request, IntPtr argument)
    {
        while (true)
        {
            int rc = ioctl(fd, request, argument);
            if (rc >= 0 || Errno != Eintr)
            {
                return rc;
            }
        }
    }

    [DllImport("libc")]
    private static extern uint geteuid();

    [DllImport("libc", SetLastError = true)]
    private static extern int chmod([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int mode);

    [DllImport("libc", SetLastError = true)]
    private static extern int getsockopt(int fd, int level, int optname, byte[] optval, ref int optlen);

    [DllImport("libc", SetLastError = true)]
    private static extern int open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

    [DllImport("libc", SetLastError = true)]
    private static extern int close(int fd);

    [DllImport("libc", SetLastError = true)]
    private static extern nint pread(int fd, IntPtr buffer, nuint count, long offset);

    [DllImport("libc", SetLastError = true)]
    private static extern nint pwrite(int fd, IntPtr buffer, nuint count, long offset);

    [DllImport("libc", SetLastError = true)]
    private static extern int fsync(int fd);

    [DllImport("libc", SetLastError = true)]
    private static extern int ioctl(int fd, nuint request, IntPtr argument);

    [DllImport("libc", SetLastError = true)]
    private static extern int posix_fadvise(int fd, long offset, long length, int advice);
}
