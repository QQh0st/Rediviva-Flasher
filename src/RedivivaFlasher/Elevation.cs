// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Runtime.Versioning;

namespace RedivivaFlasher;

/// <summary>
/// The window asks this before it enables a write. The app manifest already
/// requests administrator rights on Windows. A build without the Windows disk
/// code reports that it is not elevated, so the write buttons stay off.
/// </summary>
public static class Elevation
{
    public static bool Current()
    {
#if WINDOWS_DISK
#pragma warning disable CA1416
        return IsWindowsAdmin();
#pragma warning restore CA1416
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
