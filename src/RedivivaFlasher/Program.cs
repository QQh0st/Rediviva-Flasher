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
