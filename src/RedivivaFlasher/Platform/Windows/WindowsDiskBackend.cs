// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan
//
// Adapted from the approach in ROCKNIX ImageBurner (GPL-2.0):
// https://github.com/ROCKNIX/ImageBurner
// Services/DriveDetector.cs lists removable disks with WMI and skips the system disk.
// Services/ImageWriter.cs locks and dismounts volumes before the raw write.

using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Disk;

namespace RedivivaFlasher.Platform.Windows;

/// <summary>
/// Lists removable disks and opens one for a raw write.
/// A disk is removable when Windows reports a USB interface, removable media,
/// or a USBSTOR id. Card readers often say the media type is "fixed". Those
/// still count as removable when they are USB, because that is the SD card.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsDiskBackend : IDiskBackend
{
    public bool IsSupported => true;

    public IReadOnlyList<DiskInfo> ListDisks()
    {
        var found = new List<DiskInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT DeviceID, Model, Size, MediaType, InterfaceType, PNPDeviceID FROM Win32_DiskDrive");
            foreach (ManagementObject drive in searcher.Get())
            {
                using (drive)
                {
                    var info = Describe(drive);
                    if (info is not null && DiskSafety.CheckList(info).Allowed)
                    {
                        found.Add(info);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is ManagementException or IOException)
        {
            throw new IOException(StepFailure.Format("Listing disks", ex), ex);
        }

        return found;
    }

    public IDiskWriteSession OpenForRead(DiskInfo disk)
    {
        var current = FindListed(disk.Id);
        var decision = DiskSafety.CheckList(current);
        if (!decision.Allowed)
        {
            throw new DiskSafetyException(decision.Reason ?? "This disk is not removable.");
        }

        var diskHandle = OpenPhysical(current.Id, write: false);
        try
        {
            int sectorSize = ReadSectorSize(diskHandle);
            long length = ReadLength(diskHandle, current.SizeBytes);
            var stream = new RawDiskStream(diskHandle, sectorSize, length, writable: false);
            return new WindowsDiskSession(stream, [], diskHandle, refreshPartitionTable: false);
        }
        catch
        {
            diskHandle.Dispose();
            throw;
        }
    }

    public IDiskWriteSession OpenForWrite(DiskInfo disk, WriteAuthorization authorization)
    {
        // Check again against a fresh listing so a stale row cannot name a different disk.
        var current = FindListed(disk.Id);
        DiskSafety.EnsureCanWrite(current, authorization);

        var volumes = new List<SafeFileHandle>();
        try
        {
            foreach (var path in VolumePaths(current.Id))
            {
                volumes.Add(LockAndDismount(path));
            }

            var diskHandle = OpenPhysical(current.Id, write: true);
            try
            {
                int sectorSize = ReadSectorSize(diskHandle);
                long length = ReadLength(diskHandle, current.SizeBytes);
                var stream = new RawDiskStream(diskHandle, sectorSize, length, writable: true);
                return new WindowsDiskSession(stream, volumes, diskHandle, refreshPartitionTable: true);
            }
            catch
            {
                diskHandle.Dispose();
                throw;
            }
        }
        catch
        {
            Release(volumes, updateProperties: false, physical: null);
            throw;
        }
    }

    private static DiskInfo? Describe(ManagementObject drive)
    {
        string? rawId = drive["DeviceID"]?.ToString();
        if (string.IsNullOrWhiteSpace(rawId))
        {
            return null;
        }

        // WMI sometimes returns .\PHYSICALDRIVE1. CreateFile wants \\.\PHYSICALDRIVE1.
        string id = rawId.StartsWith(".\\", StringComparison.Ordinal) ? "\\" + rawId : rawId;
        string model = drive["Model"]?.ToString()?.Trim() ?? "";
        if (model.Length == 0)
        {
            model = id;
        }

        long.TryParse(drive["Size"]?.ToString(), out long size);
        string media = (drive["MediaType"]?.ToString() ?? "").ToLowerInvariant();
        string iface = (drive["InterfaceType"]?.ToString() ?? "").ToUpperInvariant();
        string pnp = (drive["PNPDeviceID"]?.ToString() ?? "").ToUpperInvariant();
        bool removable = iface == "USB"
            || media.Contains("removable", StringComparison.Ordinal)
            || pnp.StartsWith("USBSTOR", StringComparison.Ordinal);

        return new DiskInfo
        {
            Id = id,
            Name = model,
            SizeBytes = size,
            IsRemovable = removable,
            IsSystemDisk = IsSystemDisk(id),
            IsFixed = !removable
        };
    }

    private static bool IsSystemDisk(string physicalId)
    {
        return VolumeLocator.ContainsSystemDrive(VolumeLocator.LockPaths(physicalId));
    }

    private static IReadOnlyList<string> VolumePaths(string physicalId)
    {
        // No partitions means there is nothing to dismount. That is not an error.
        return VolumeLocator.LockPaths(physicalId);
    }

    private static SafeFileHandle LockAndDismount(string volumePath)
    {
        // Lock and dismount need write access on the volume. The read path
        // does not open a volume handle, so it never issues these calls.
        var handle = NativeMethods.CreateFile(
            volumePath,
            NativeMethods.GenericRead | NativeMethods.GenericWrite,
            NativeMethods.FileShareRead | NativeMethods.FileShareWrite,
            IntPtr.Zero,
            3, // OPEN_EXISTING
            0,
            IntPtr.Zero);

        string label = VolumeLocator.DisplayName(volumePath);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            throw Win32("Locking volume " + label);
        }

        try
        {
            if (!Control(handle, NativeMethods.FsctlLockVolume))
            {
                throw Win32("Locking volume " + label);
            }

            if (!Control(handle, NativeMethods.FsctlDismountVolume))
            {
                Control(handle, NativeMethods.FsctlUnlockVolume);
                throw Win32("Dismounting " + label);
            }

            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private DiskInfo FindListed(string id)
    {
        foreach (var candidate in ListDisks())
        {
            if (string.Equals(candidate.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        throw new DiskSafetyException("Opening the disk. This disk is not removable.");
    }

    private static SafeFileHandle OpenPhysical(string physicalId, bool write)
    {
        uint access = write
            ? NativeMethods.GenericRead | NativeMethods.GenericWrite
            : NativeMethods.GenericRead;
        // NO_BUFFERING keeps Windows from caching the card. WRITE_THROUGH is
        // left off: it waits for the card after every WriteFile, which held a
        // full flash to several minutes. The session flushes once when the
        // write is finished. That is the same shape Imager-style tools use.
        uint flags = NativeMethods.FileFlagNoBuffering;
        var handle = NativeMethods.CreateFile(
            physicalId,
            access,
            NativeMethods.FileShareRead | NativeMethods.FileShareWrite,
            IntPtr.Zero,
            3,
            flags,
            IntPtr.Zero);

        if (handle.IsInvalid)
        {
            handle.Dispose();
            throw Win32(write ? "Opening the disk" : "Reading the card");
        }

        return handle;
    }

    private static int ReadSectorSize(SafeFileHandle disk)
    {
        bool ok = NativeMethods.DeviceIoControl(
            disk,
            NativeMethods.IoctlDiskGetDriveGeometry,
            IntPtr.Zero,
            0,
            out NativeMethods.DiskGeometry geometry,
            (uint)Marshal.SizeOf<NativeMethods.DiskGeometry>(),
            out _,
            IntPtr.Zero);

        if (ok && geometry.BytesPerSector >= 512)
        {
            return (int)geometry.BytesPerSector;
        }

        return 512;
    }

    private static long ReadLength(SafeFileHandle disk, long fallback)
    {
        bool ok = NativeMethods.DeviceIoControl(
            disk,
            NativeMethods.IoctlDiskGetLengthInfo,
            IntPtr.Zero,
            0,
            out NativeMethods.DiskLength length,
            (uint)Marshal.SizeOf<NativeMethods.DiskLength>(),
            out _,
            IntPtr.Zero);

        if (ok && length.Length > 0)
        {
            return length.Length;
        }

        return fallback;
    }

    private static bool Control(SafeFileHandle handle, uint code)
    {
        return NativeMethods.DeviceIoControl(handle, code, IntPtr.Zero, 0, IntPtr.Zero, 0, out _, IntPtr.Zero);
    }

    private static void Release(List<SafeFileHandle> volumes, bool updateProperties, SafeFileHandle? physical)
    {
        if (updateProperties && physical is not null && !physical.IsInvalid && !physical.IsClosed)
        {
            Control(physical, NativeMethods.IoctlDiskUpdateProperties);
        }

        foreach (var volume in volumes)
        {
            if (!volume.IsInvalid && !volume.IsClosed)
            {
                Control(volume, NativeMethods.FsctlUnlockVolume);
                volume.Dispose();
            }
        }
    }

    private static IOException Win32(string step)
    {
        int code = Marshal.GetLastWin32Error();
        return new IOException(step + ". Windows error " + code + ".");
    }

    /// <summary>Holds the locked volumes until the write is finished.</summary>
    private sealed class WindowsDiskSession : IDiskWriteSession
    {
        private readonly List<SafeFileHandle> _volumes;
        private readonly SafeFileHandle _physical;
        private bool _disposed;

        private readonly bool _refreshPartitionTable;

        public WindowsDiskSession(
            RawDiskStream stream,
            List<SafeFileHandle> volumes,
            SafeFileHandle physical,
            bool refreshPartitionTable)
        {
            Stream = stream;
            _volumes = volumes;
            _physical = physical;
            _refreshPartitionTable = refreshPartitionTable;
        }

        public Stream Stream { get; }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            // FlushFileBuffers needs write access. A read opened for the repair
            // screen must not call it.
            if (Stream.CanWrite)
            {
                try
                {
                    Stream.Flush();
                }
                catch (IOException)
                {
                    // Still unlock. The caller already saw the write error.
                }
            }

            // Update the partition table while the disk handle is still open,
            // then close it. The stream does not own the handle.
            Release(_volumes, updateProperties: _refreshPartitionTable, _physical);
            Stream.Dispose();
            _physical.Dispose();
            _disposed = true;
        }
    }
}
