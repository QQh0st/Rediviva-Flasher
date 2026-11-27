// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Devices;

/// <summary>
/// One handheld from devices.json. The wizard shows <see cref="DisplayName"/>
/// and <see cref="Warning"/>. <see cref="Notes"/> is for the person editing the file.
/// </summary>
public sealed class DeviceModel
{
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>
    /// The other model software cannot tell this one apart from, or null when
    /// there is no such pair. RG35XX (2024) and RG35XX SP are null.
    /// </summary>
    public string? PairWith { get; init; }

    public required string Warning { get; init; }

    public string Notes { get; init; } = "";

    /// <summary>False when a device-tree name could not be checked against the Rediviva tree.</summary>
    public bool Verified { get; init; }

    public required IReadOnlyList<PanelVariant> Panels { get; init; }

    /// <summary>The panel with this id, or null when the model does not have it.</summary>
    public PanelVariant? FindPanel(string panelId)
    {
        foreach (var panel in Panels)
        {
            if (string.Equals(panel.Id, panelId, StringComparison.Ordinal))
            {
                return panel;
            }
        }

        return null;
    }
}

/// <summary>
/// One panel choice. <see cref="Dtb"/> is the file name inside device_trees, including ".dtb".
/// </summary>
public sealed class PanelVariant
{
    /// <summary>"original", "rev6", or "v2".</summary>
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    public required string Dtb { get; init; }

    public required string Warning { get; init; }

    public bool Verified { get; init; }
}
