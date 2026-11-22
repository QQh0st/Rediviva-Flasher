// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using Avalonia.Controls;

namespace RedivivaFlasher;

/// <summary>
/// The single window. Later steps fill it with the flash wizard and the repair tab.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }
}
