// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace RedivivaFlasher.Platform.Windows;

/// <summary>
/// Finds the volumes on one physical disk so they can be locked before a write.
/// Partitions come from the Windows Storage API (MSFT_Partition), keyed by disk
/// number. A disk with no partitions has nothing to dismount, and that is not
/// an error. The old ASSOCIATORS query against the escaped device id returned
/// "Not found" for a real disk.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class VolumeLocator
{
    private const uint IoctlVolumeGetDiskExtents = 0x00560000;

    public static IReadOnlyList<string> LockPaths(string physicalId)
    {
        int diskNumber = DiskNumber(physicalId);
        try
        {
            return FromStorage(diskNumber);
        }
        catch (ManagementException ex)
        {
            try
            {
                return FromVolumeExtents(diskNumber);
            }
            catch (Exception fallback) when (fallback is not OutOfMemoryException)
            {
                throw new IOException(
                    "Listing volumes on disk " + diskNumber + ". " + ex.Message,
                    fallback);
            }
        }
    }

    public static bool ContainsSystemDrive(IReadOnlyList<string> lockPaths)
    {
        string? root = Path.GetPathRoot(Environment.SystemDirectory);
        if (string.IsNullOrEmpty(root))
        {
            return false;
        }

        string system = @"\\.\" + root.TrimEnd('\\');
        foreach (var path in lockPaths)
        {
            if (string.Equals(path, system, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static string DisplayName(string lockPath)
    {
        const string prefix = @"\\.\";
        if (lockPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return lockPath[prefix.Length..];
        }

        return lockPath;
    }

    private static int DiskNumber(string physicalId)
    {
        const string marker = "PHYSICALDRIVE";
        int index = physicalId.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index >= 0 && int.TryParse(physicalId[(index + marker.Length)..], out int number))
        {
            return number;
        }

        throw new IOException("Listing volumes. The disk path has no drive number.");
    }

    private static IReadOnlyList<string> FromStorage(int diskNumber)
    {
        var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
        scope.Connect();
        var query = new ObjectQuery(
            "SELECT DiskNumber, DriveLetter, AccessPaths FROM MSFT_Partition WHERE DiskNumber = " + diskNumber);
        using var searcher = new ManagementObjectSearcher(scope, query);
        var paths = new List<string>();
        foreach (ManagementObject partition in searcher.Get())
        {
            using (partition)
            {
                AddPartition(paths, partition["DriveLetter"], partition["AccessPaths"]);
            }
        }

        return Distinct(paths);
    }

    private static void AddPartition(List<string> paths, object? driveLetter, object? accessPaths)
    {
        string? letter = AsDrive(driveLetter);
        if (letter is not null)
        {
            paths.Add(@"\\.\" + letter);
            return;
        }

        foreach (var entry in AccessPathList(accessPaths))
        {
            string? device = AsVolumeDevice(entry);
            if (device is not null)
            {
                paths.Add(device);
                return;
            }
        }
    }

    private static IEnumerable<string> AccessPathList(object? accessPaths)
    {
        switch (accessPaths)
        {
            case string[] list:
                return list;
            case string one:
                return [one];
            default:
                return [];
        }
    }

    private static string? AsDrive(object? value)
    {
        char letter = value switch
        {
            char c => c,
            ushort number => (char)number,
            int number when number is >= 0 and <= char.MaxValue => (char)number,
            string text when text.Length > 0 => text[0],
            _ => '\0'
        };

        if (letter is >= 'A' and <= 'Z' or >= 'a' and <= 'z')
        {
            return char.ToUpperInvariant(letter) + ":";
        }

        return null;
    }

    /// <summary>"\\?\Volume{guid}\" becomes "\\.\Volume{guid}", which CreateFile can lock.</summary>
    private static string? AsVolumeDevice(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string trimmed = path.Trim();
        if (trimmed.Length >= 2 && trimmed[1] == ':' )
        {
            return @"\\.\" + char.ToUpperInvariant(trimmed[0]) + ":";
        }

        if (trimmed.StartsWith(@"\\?\Volume{", StringComparison.OrdinalIgnoreCase))
        {
            return @"\\.\" + trimmed[4..].TrimEnd('\\');
        }

        return null;
    }

    private static IReadOnlyList<string> FromVolumeExtents(int diskNumber)
    {
        var paths = new List<string>();
        var name = new StringBuilder(256);
        IntPtr find = FindFirstVolume(name, (uint)name.Capacity);
        if (find == new IntPtr(-1))
        {
            // No volumes on the machine. Nothing to dismount.
            return paths;
        }

        try
        {
            do
            {
                if (VolumeIsOnDisk(name.ToString(), diskNumber))
                {
                    string? mount = MountPath(name.ToString());
                    paths.Add(mount ?? AsVolumeDevice(name.ToString()) ?? name.ToString());
                }
            }
            while (FindNextVolume(find, name, (uint)name.Capacity));
        }
        finally
        {
            FindVolumeClose(find);
        }

        return Distinct(paths);
    }

    private static bool VolumeIsOnDisk(string volumeName, int diskNumber)
    {
        string? device = AsVolumeDevice(volumeName);
        if (device is null)
        {
            return false;
        }

        var handle = NativeMethods.CreateFile(
            device,
            NativeMethods.GenericRead,
            NativeMethods.FileShareRead | NativeMethods.FileShareWrite,
            IntPtr.Zero,
            3,
            0,
            IntPtr.Zero);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return false;
        }

        try
        {
            var raw = new byte[24];
            var pin = GCHandle.Alloc(raw, GCHandleType.Pinned);
            try
            {
                bool ok = NativeMethods.DeviceIoControl(
                    handle,
                    IoctlVolumeGetDiskExtents,
                    IntPtr.Zero,
                    0,
                    pin.AddrOfPinnedObject(),
                    (uint)raw.Length,
                    out _,
                    IntPtr.Zero);
                if (!ok)
                {
                    return false;
                }

                uint count = BitConverter.ToUInt32(raw, 0);
                uint disk = BitConverter.ToUInt32(raw, 4);
                return count > 0 && disk == (uint)diskNumber;
            }
            finally
            {
                pin.Free();
            }
        }
        finally
        {
            handle.Dispose();
        }
    }

    private static string? MountPath(string volumeName)
    {
        var buffer = new char[512];
        if (!GetVolumePathNamesForVolumeName(volumeName, buffer, (uint)buffer.Length, out uint needed) || needed < 4)
        {
            return null;
        }

        string text = new string(buffer, 0, (int)needed).TrimEnd('\0');
        return AsVolumeDevice(text);
    }

    private static IReadOnlyList<string> Distinct(List<string> paths)
    {
        var unique = new List<string>();
        foreach (var path in paths)
        {
            bool seen = false;
            foreach (var existing in unique)
            {
                if (string.Equals(existing, path, StringComparison.OrdinalIgnoreCase))
                {
                    seen = true;
                    break;
                }
            }

            if (!seen)
            {
                unique.Add(path);
            }
        }

        return unique;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindFirstVolume(StringBuilder volumeName, uint bufferLength);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool FindNextVolume(IntPtr find, StringBuilder volumeName, uint bufferLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FindVolumeClose(IntPtr find);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumePathNamesForVolumeName(
        string volumeName,
        char[] buffer,
        uint bufferLength,
        out uint returnLength);
}
