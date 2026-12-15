// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Disk;

namespace RedivivaFlasher;

/// <summary>
/// Picks the disk backend for this build. Windows and Linux get a raw-disk
/// implementation. Any other build can open the window, and it refuses to write.
/// </summary>
public static class DiskBackends
{
    public static IDiskBackend Create()
    {
#if WINDOWS_DISK
#pragma warning disable CA1416 // The Windows backend is only constructed in a Windows build.
        return new Platform.Windows.WindowsDiskBackend();
#pragma warning restore CA1416
#elif LINUX_DISK
        // Root (the helper, or someone who started the whole program as root)
        // opens the device in this process. A normal user gets the backend
        // that starts a short-lived pkexec helper instead of a root GUI.
        if (Platform.Linux.LinuxElevation.IsRoot)
        {
            return new Platform.Linux.LinuxDiskBackend();
        }

        return new Platform.Linux.ElevatedLinuxDiskBackend();
#else
        return new UnsupportedDiskBackend();
#endif
    }
}

/// <summary>Used when this build has no raw-disk code.</summary>
public sealed class UnsupportedDiskBackend : IDiskBackend
{
    public bool IsSupported => false;

    public IReadOnlyList<DiskInfo> ListDisks()
    {
        return [];
    }

    public IDiskWriteSession OpenForRead(DiskInfo disk)
    {
        throw new PlatformNotSupportedException(
            "Raw disk access is implemented for Windows and Linux. This build cannot read a card.");
    }

    public IDiskWriteSession OpenForWrite(DiskInfo disk, WriteAuthorization authorization)
    {
        throw new PlatformNotSupportedException(
            "Raw disk writes are implemented for Windows and Linux. This build cannot write a card.");
    }
}
