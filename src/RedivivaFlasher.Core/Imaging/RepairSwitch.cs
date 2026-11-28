// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// When the combined memory-and-screen repair may run. A disk and one real
/// change are enough. A card that already matches the picked memory and screen
/// is named by <see cref="UnchangedNote"/> and the button stays off.
/// An unmatched bootloader or an unmatched dtb.img does not block a change.
/// </summary>
public static class RepairSwitch
{
    public static bool MemoryDiffers(MemoryKind? picked, string? detectedName)
    {
        if (picked is null)
        {
            return false;
        }

        return RepairGate.Match(picked.Value, detectedName) != CardMemoryMatch.Same;
    }

    /// <summary>
    /// True when <paramref name="pickedFile"/> is not one of the device_trees
    /// files whose bytes equal dtb.img. Two files with the same hash both count
    /// as the screen the card has now.
    /// </summary>
    public static bool ScreenDiffers(string? pickedFile, IReadOnlyList<string> matchedFiles)
    {
        if (string.IsNullOrEmpty(pickedFile))
        {
            return false;
        }

        foreach (var name in matchedFiles)
        {
            if (string.Equals(name, pickedFile, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public static bool CanApply(bool diskSelected, bool memoryDiffers, bool screenDiffers)
    {
        return diskSelected && (memoryDiffers || screenDiffers);
    }

    /// <summary>
    /// The sentence shown when the picked memory and screen are already on the
    /// card. Null when a disk is missing, nothing is picked, or a choice differs.
    /// </summary>
    public static string? UnchangedNote(
        bool diskSelected,
        bool memoryDiffers,
        bool screenDiffers,
        bool memoryPicked,
        bool screenPicked)
    {
        if (!diskSelected || memoryDiffers || screenDiffers)
        {
            return null;
        }

        if (memoryPicked && screenPicked)
        {
            return "This card already has this memory and screen.";
        }

        if (memoryPicked)
        {
            return "This card already has this memory.";
        }

        if (screenPicked)
        {
            return "This card already has this screen.";
        }

        return null;
    }
}
