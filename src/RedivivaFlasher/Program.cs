// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using Avalonia;

namespace RedivivaFlasher;

/// <summary>
/// Process entry. Avalonia builds the app here, then opens the main window.
/// </summary>
internal static class Program
{
    // STAThread matters on Windows, where the UI talks to COM. Other systems ignore it.
    [STAThread]
    public static void Main(string[] args)
    {
#if LINUX_DISK
        // pkexec starts this same binary again. That process is root and must
        // not open a window. It only serves one disk session, then exits.
        if (args.Length > 0 && args[0] == "--disk-helper")
        {
            Environment.Exit(Platform.Linux.DiskHelperServer.Run(args));
        }
#endif
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// Separated from Main so a test or a previewer can build the same app
    /// without opening a window.
    /// </summary>
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
