// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan
//
// Adapted from the approach in ROCKNIX ImageBurner (GPL-2.0):
// https://github.com/ROCKNIX/ImageBurner
// Services/NativeMethods.cs declares the same lock, dismount, and raw-write calls.

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RedivivaFlasher.Platform.Windows;

/// <summary>
/// Windows calls used to lock a volume and write the raw disk.
/// The constants are the documented control codes. Buffers passed to a
/// handle opened with FILE_FLAG_NO_BUFFERING have to be sector aligned.
/// </summary>
internal static class NativeMethods
{
    public const uint GenericRead = 0x80000000;
    public const uint GenericWrite = 0x40000000;
    public const uint FileShareRead = 0x00000001;
    public const uint FileShareWrite = 0x00000002;
    public const uint FileFlagNoBuffering = 0x20000000;
    public const uint FileFlagWriteThrough = 0x80000000;

    public const uint FsctlLockVolume = 0x00090018;
    public const uint FsctlUnlockVolume = 0x0009001C;
    public const uint FsctlDismountVolume = 0x00090020;
    public const uint IoctlDiskGetDriveGeometry = 0x00070000;
    public const uint IoctlDiskGetLengthInfo = 0x0007405C;
    public const uint IoctlDiskUpdateProperties = 0x00070140;

    public const uint FileBegin = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct DiskGeometry
    {
        public long Cylinders;
        public int MediaType;
        public uint TracksPerCylinder;
        public uint SectorsPerTrack;
        public uint BytesPerSector;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DiskLength
    {
        public long Length;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern SafeFileHandle CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        IntPtr securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool ReadFile(
        SafeFileHandle handle,
        IntPtr buffer,
        int bytesToRead,
        out int bytesRead,
        IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool WriteFile(
        SafeFileHandle handle,
        IntPtr buffer,
        int bytesToWrite,
        out int bytesWritten,
        IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool FlushFileBuffers(SafeFileHandle handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool SetFilePointerEx(
        SafeFileHandle handle,
        long distance,
        IntPtr newPointer,
        uint moveMethod);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool DeviceIoControl(
        SafeFileHandle handle,
        uint controlCode,
        IntPtr inBuffer,
        uint inSize,
        IntPtr outBuffer,
        uint outSize,
        out uint bytesReturned,
        IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool DeviceIoControl(
        SafeFileHandle handle,
        uint controlCode,
        IntPtr inBuffer,
        uint inSize,
        out DiskGeometry geometry,
        uint outSize,
        out uint bytesReturned,
        IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool DeviceIoControl(
        SafeFileHandle handle,
        uint controlCode,
        IntPtr inBuffer,
        uint inSize,
        out DiskLength length,
        uint outSize,
        out uint bytesReturned,
        IntPtr overlapped);
}
