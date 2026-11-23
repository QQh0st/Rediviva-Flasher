// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace RedivivaFlasher;

/// <summary>
/// The single window. The flash steps and the repair tab are filled from docs/DESIGN.md.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var wizard = new MainViewModel(DiskBackends.Create(), Elevation.Current());
        wizard.PickImage = PickImageAsync;
        DataContext = wizard;
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // Once the image write has started there is no cancel. Closing would
        // leave a half-written card, so the close is ignored until it finishes.
        if (DataContext is MainViewModel wizard && wizard.IsWriting)
        {
            e.Cancel = true;
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        if (DataContext is MainViewModel wizard)
        {
            wizard.Dispose();
        }

        base.OnClosed(e);
    }

    private async Task<string?> PickImageAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = WizardText.ImageDialogTitle,
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType(WizardText.ImageFilter)
                {
                    Patterns = ["*.img.gz"]
                }
            ]
        });

        if (files.Count == 0)
        {
            return null;
        }

        // An empty string means the dialog returned a file this program cannot read by path.
        return files[0].TryGetLocalPath() ?? "";
    }
}
