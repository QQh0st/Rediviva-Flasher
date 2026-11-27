// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Devices;

/// <summary>
/// Which panel or model a repair offers. The repair tab shows this choice
/// and then copies that device tree. It does not decide by probing the handheld.
/// </summary>
public static class RepairChoice
{
    /// <summary>
    /// The other panel on this model, or null when the model has only one.
    /// </summary>
    public static PanelVariant? OtherPanel(DeviceModel model, string currentPanelId)
    {
        if (model.Panels.Count < 2)
        {
            return null;
        }

        foreach (var panel in model.Panels)
        {
            if (!string.Equals(panel.Id, currentPanelId, StringComparison.Ordinal))
            {
                return panel;
            }
        }

        return null;
    }

    /// <summary>
    /// The same panel family on another model. Rev6 stays Rev6 and v2 stays v2.
    /// A model that does not have that panel uses Original.
    /// </summary>
    public static PanelVariant MatchFamily(DeviceModel model, string panelId)
    {
        return model.FindPanel(panelId)
            ?? model.FindPanel("original")
            ?? model.Panels[0];
    }
}
