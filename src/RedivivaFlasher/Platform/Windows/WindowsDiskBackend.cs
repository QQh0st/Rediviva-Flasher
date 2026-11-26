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
        catch (ManagementException ex)
        {
            throw new IOException("Windows could not list disks. " + ex.Message, ex);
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
            var stream = new RawDiskStream(diskHandle, sectorSize, length);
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
                var stream = new RawDiskStream(diskHandle, sectorSize, length);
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
        string? root = Path.GetPathRoot(Environment.SystemDirectory);
        if (string.IsNullOrEmpty(root))
        {
            return false;
        }

        string systemDrive = root.TrimEnd('\\');
        try
        {
            foreach (var letter in LogicalDisks(physicalId))
            {
                if (string.Equals(letter, systemDrive, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch (ManagementException)
        {
            // A disk with no partitions throws here. It is not the system disk.
            return false;
        }

        return false;
    }

    private static List<string> LogicalDisks(string physicalId)
    {
        var letters = new List<string>();
        string escaped = physicalId.Replace("\\", "\\\\", StringComparison.Ordinal);
        using var partitions = new ManagementObjectSearcher(
            $"ASSOCIATORS OF {{Win32_DiskDrive.DeviceID='{escaped}'}} WHERE AssocClass = Win32_DiskDriveToDiskPartition");
        foreach (ManagementObject partition in partitions.Get())
        {
            using (partition)
            {
                string? partitionId = partition["DeviceID"]?.ToString();
                if (string.IsNullOrEmpty(partitionId))
                {
                    continue;
                }

                using var logicals = new ManagementObjectSearcher(
                    $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{partitionId}'}} WHERE AssocClass = Win32_LogicalDiskToPartition");
                foreach (ManagementObject logical in logicals.Get())
                {
                    using (logical)
                    {
                        string? letter = logical["DeviceID"]?.ToString();
                        if (!string.IsNullOrEmpty(letter))
                        {
                            letters.Add(letter);
                        }
                    }
                }
            }
        }

        return letters;
    }

    private static List<string> VolumePaths(string physicalId)
    {
        var paths = new List<string>();
        foreach (var letter in LogicalDisks(physicalId))
        {
            // "D:" becomes "\\.\D:" which is the volume CreateFile can lock.
            string trimmed = letter.TrimEnd('\\');
            paths.Add(@"\\.\" + trimmed);
        }

        return paths;
    }

    private static SafeFileHandle LockAndDismount(string volumePath)
    {
        var handle = NativeMethods.CreateFile(
            volumePath,
            NativeMethods.GenericRead | NativeMethods.GenericWrite,
            NativeMethods.FileShareRead | NativeMethods.FileShareWrite,
            IntPtr.Zero,
            3, // OPEN_EXISTING
            0,
            IntPtr.Zero);

        if (handle.IsInvalid)
        {
            handle.Dispose();
            throw Win32("Could not lock the card. Close any window that has it open and try again.");
        }

        try
        {
            if (!Control(handle, NativeMethods.FsctlLockVolume))
            {
                throw Win32("Could not lock the card. Close any window that has it open and try again.");
            }

            if (!Control(handle, NativeMethods.FsctlDismountVolume))
            {
                Control(handle, NativeMethods.FsctlUnlockVolume);
                throw Win32("Could not dismount the card. Close any window that has it open and try again.");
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

        throw new DiskSafetyException("This disk is not removable.");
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
            throw Win32("Windows refused the raw disk. Run this program as administrator.");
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

    private static IOException Win32(string message)
    {
        int code = Marshal.GetLastWin32Error();
        return new IOException($"{message} Windows error {code}.");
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

            try
            {
                Stream.Flush();
            }
            catch (IOException)
            {
                // Still unlock. The caller already saw the write error.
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
