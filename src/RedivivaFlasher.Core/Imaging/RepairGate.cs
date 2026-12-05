// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>How the bootloader at 8 KiB relates to the memory the user picked.</summary>
public enum CardMemoryMatch
{
    Unmatched,
    Same,
    Opposite
}

/// <summary>
/// When the memory switch may run. A picked disk and a picked memory are enough.
/// An unmatched bootloader does not block the switch. A card that already has
/// the picked memory is named in <see cref="AlreadyApplied"/> and still allowed.
/// A DDR4 image with a DDR3 choice is <see cref="CardMemoryMatch.Opposite"/>
/// and is allowed. The image file is not required to match the choice.
/// </summary>
public static class RepairGate
{
    public static bool CanSwitchMemory(bool diskSelected, bool memorySelected, CardMemoryMatch match)
    {
        bool anyCard = match is CardMemoryMatch.Unmatched or CardMemoryMatch.Same or CardMemoryMatch.Opposite;
        return diskSelected && memorySelected && anyCard;
    }

    public static CardMemoryMatch Match(MemoryKind target, string? detectedName)
    {
        if (detectedName is null)
        {
            return CardMemoryMatch.Unmatched;
        }

        return detectedName == ImageBootloader.KindName(target)
            ? CardMemoryMatch.Same
            : CardMemoryMatch.Opposite;
    }

    /// <summary>
    /// The sentence shown when the picked memory is already on the card.
    /// Null when the card is unmatched or has the other memory.
    /// </summary>
    public static string? AlreadyApplied(MemoryKind target, string? detectedName)
    {
        if (Match(target, detectedName) != CardMemoryMatch.Same)
        {
            return null;
        }

        return "This card already has the " + ImageBootloader.KindName(target) + " bootloader.";
    }

    /// <summary>
    /// The memory a no-power repair offers. A card whose bootloader matched
    /// offers only the other type, already selected. An unmatched bootloader
    /// offers both, with neither selected.
    /// </summary>
    public static MemoryOffer Offer(string? detectedName)
    {
        if (detectedName == ImageBootloader.KindName(MemoryKind.Ddr4))
        {
            return new MemoryOffer([MemoryKind.Ddr3], MemoryKind.Ddr3);
        }

        if (detectedName == ImageBootloader.KindName(MemoryKind.Ddr3))
        {
            return new MemoryOffer([MemoryKind.Ddr4], MemoryKind.Ddr4);
        }

        return new MemoryOffer([MemoryKind.Ddr3, MemoryKind.Ddr4], null);
    }
}

/// <summary>The memory choices for a no-power repair, and which one starts selected.</summary>
public readonly record struct MemoryOffer(IReadOnlyList<MemoryKind> Choices, MemoryKind? Preselected);
