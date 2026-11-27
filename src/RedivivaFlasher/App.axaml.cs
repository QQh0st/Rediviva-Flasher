// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using RedivivaFlasher.Core;

namespace RedivivaFlasher;

/// <summary>
/// Application object. It loads the XAML styles and shows the main window.
/// </summary>
public class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
            Dispatcher.UIThread.UnhandledException += (_, args) =>
            {
                if (desktop.MainWindow?.DataContext is MainViewModel model)
                {
                    model.ShowFailure(StepFailure.Format("The flasher", args.Exception));
                    args.Handled = true;
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
