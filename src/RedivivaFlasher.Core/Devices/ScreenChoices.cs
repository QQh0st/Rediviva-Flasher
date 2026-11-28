// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Devices;

/// <summary>
/// One handheld the repair tab can aim a card at. Built from the files in
/// that card's device_trees directory, not from a list kept in the program.
/// </summary>
public sealed class ScreenDevice
{
    public required string Key { get; init; }

    public required string DisplayName { get; init; }

    public required IReadOnlyList<ScreenPanel> Panels { get; init; }
}

/// <summary>
/// One screen for a <see cref="ScreenDevice"/>. <see cref="DtbFileName"/> is
/// the file name on the card, which is what gets copied to dtb.img.
/// </summary>
public sealed class ScreenPanel
{
    public required string Key { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>The file name inside device_trees, as the card spells it.</summary>
    public required string DtbFileName { get; init; }
}

/// <summary>
/// Turns the card's device-tree file names into handhelds and panels.
/// devices.json supplies the friendly name when it lists that file.
/// A file with no entry keeps its file name.
/// </summary>
public static class ScreenChoices
{
    public static IReadOnlyList<ScreenDevice> FromFiles(IReadOnlyList<string> fileNames, DeviceCatalog? catalog)
    {
        var remaining = new List<string>(fileNames);
        var devices = new List<ScreenDevice>();
        if (catalog is not null)
        {
            foreach (var model in catalog.Models)
            {
                var panels = new List<ScreenPanel>();
                foreach (var panel in model.Panels)
                {
                    string? file = TakeFile(remaining, panel.Dtb);
                    if (file is null)
                    {
                        continue;
                    }

                    panels.Add(new ScreenPanel
                    {
                        Key = panel.Id,
                        DisplayName = panel.DisplayName,
                        DtbFileName = file
                    });
                }

                if (panels.Count == 0)
                {
                    continue;
                }

                devices.Add(new ScreenDevice
                {
                    Key = model.Id,
                    DisplayName = model.DisplayName,
                    Panels = panels
                });
            }
        }

        foreach (var file in remaining)
        {
            devices.Add(Fallback(file));
        }

        return devices;
    }

    private static ScreenDevice Fallback(string file)
    {
        return new ScreenDevice
        {
            Key = "file:" + file,
            DisplayName = file,
            Panels =
            [
                new ScreenPanel
                {
                    Key = file,
                    DisplayName = file,
                    DtbFileName = file
                }
            ]
        };
    }

    /// <summary>Removes the card's spelling of <paramref name="dtb"/> and returns it.</summary>
    private static string? TakeFile(List<string> remaining, string dtb)
    {
        for (int index = 0; index < remaining.Count; index++)
        {
            if (!string.Equals(remaining[index], dtb, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string found = remaining[index];
            remaining.RemoveAt(index);
            return found;
        }

        return null;
    }
}
