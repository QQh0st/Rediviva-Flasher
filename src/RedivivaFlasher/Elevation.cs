// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Runtime.Versioning;

namespace RedivivaFlasher;

/// <summary>
/// The window asks this before it enables a write. On Windows the manifest
/// already asks for administrator rights. On Linux the window stays the
/// normal user; writes are enabled when pkexec can start the disk helper.
/// </summary>
public static class Elevation
{
    public static bool Current()
    {
#if WINDOWS_DISK
#pragma warning disable CA1416
        return IsWindowsAdmin();
#pragma warning restore CA1416
#elif LINUX_DISK
        return Platform.Linux.LinuxElevation.CanWrite();
#else
        return false;
#endif
    }

#if WINDOWS_DISK
    [SupportedOSPlatform("windows")]
    private static bool IsWindowsAdmin()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        var principal = new System.Security.Principal.WindowsPrincipal(identity);
        return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }
#endif
}
