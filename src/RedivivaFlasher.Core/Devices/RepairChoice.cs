// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Devices;

/// <summary>What the person saw, which decides what a repair is allowed to write.</summary>
public enum RepairSymptom
{
    NoPower,
    BadScreen,
    WrongButtons,
    Move
}

/// <summary>Which parts of the card a symptom may change.</summary>
public enum RepairScope
{
    Memory,
    Screen,
    MemoryAndScreen
}

/// <summary>
/// Which changes a repair symptom allows, and which model a card's dtb.img
/// points at. The window follows this. It does not decide the rules itself.
/// </summary>
public static class RepairChoice
{
    public static RepairScope Scope(RepairSymptom symptom)
    {
        return symptom switch
        {
            RepairSymptom.NoPower => RepairScope.Memory,
            RepairSymptom.BadScreen => RepairScope.Screen,
            RepairSymptom.WrongButtons => RepairScope.Screen,
            RepairSymptom.Move => RepairScope.MemoryAndScreen,
            _ => throw new ArgumentOutOfRangeException(nameof(symptom), symptom, "Unhandled symptom."),
        };
    }

    public static bool ChangesMemory(RepairSymptom symptom)
    {
        var scope = Scope(symptom);
        return scope is RepairScope.Memory or RepairScope.MemoryAndScreen;
    }

    public static bool ChangesScreen(RepairSymptom symptom)
    {
        var scope = Scope(symptom);
        return scope is RepairScope.Screen or RepairScope.MemoryAndScreen;
    }

    /// <summary>
    /// The model whose device tree is on the card, when exactly one model owns
    /// a matched file. A dtb.img whose bytes match files from more than one
    /// model belongs to a board pair, so nothing is preselected.
    /// </summary>
    public static DeviceModel? PreselectedModel(DeviceCatalog catalog, IReadOnlyList<string> matchedDtbFiles)
    {
        DeviceModel? found = null;
        foreach (var model in catalog.Models)
        {
            if (!OwnsAny(model, matchedDtbFiles))
            {
                continue;
            }

            if (found is not null)
            {
                return null;
            }

            found = model;
        }

        return found;
    }

    /// <summary>
    /// The panel on <paramref name="model"/> whose file is in
    /// <paramref name="matchedDtbFiles"/>, when exactly one panel matches.
    /// </summary>
    public static PanelVariant? PreselectedPanel(DeviceModel model, IReadOnlyList<string> matchedDtbFiles)
    {
        PanelVariant? found = null;
        foreach (var panel in model.Panels)
        {
            if (!Lists(matchedDtbFiles, panel.Dtb))
            {
                continue;
            }

            if (found is not null)
            {
                return null;
            }

            found = panel;
        }

        return found;
    }

    private static bool OwnsAny(DeviceModel model, IReadOnlyList<string> matchedDtbFiles)
    {
        foreach (var panel in model.Panels)
        {
            if (Lists(matchedDtbFiles, panel.Dtb))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Lists(IReadOnlyList<string> files, string name)
    {
        foreach (var file in files)
        {
            if (string.Equals(file, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// The answers on one repair path. Choosing a different symptom drops the
/// handheld, the panel, and the memory that belonged to the previous answer.
/// Choosing the same symptom keeps them.
/// </summary>
public readonly record struct RepairSelection(
    RepairSymptom? Symptom,
    string? ModelId,
    string? PanelId,
    MemoryKind? Memory,
    bool Unsure)
{
    public static RepairSelection Choose(RepairSelection current, RepairSymptom symptom)
    {
        if (current.Symptom == symptom)
        {
            return current;
        }

        return new RepairSelection(symptom, null, null, null, false);
    }
}
