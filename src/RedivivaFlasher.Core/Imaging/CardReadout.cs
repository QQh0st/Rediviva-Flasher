// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Devices;

namespace RedivivaFlasher.Core.Imaging;

/// <summary>Handheld, panel, and memory, in the words the confirm table uses.</summary>
public readonly record struct CardFacts(string Handheld, string Panel, string Memory);

/// <summary>
/// What the card step shows under "On the card now". The plain rows match the
/// confirm table. The other three lines are the bootloader, the overlay, and dtb.img.
/// </summary>
public static class CardReadout
{
    public const string NotMatched = "not matched";
    public const string Missing = "missing";

    public static CardFacts Facts(DeviceCatalog? catalog, CardState state)
    {
        string memory = MemoryLine(state);
        if (state.DtbImageMissing)
        {
            return new CardFacts(Missing, Missing, memory);
        }

        if (catalog is null)
        {
            return new CardFacts(NotMatched, NotMatched, memory);
        }

        var model = RepairChoice.PreselectedModel(catalog, state.MatchedDtbFiles);
        if (model is null)
        {
            return new CardFacts(NotMatched, NotMatched, memory);
        }

        var panel = RepairChoice.PreselectedPanel(model, state.MatchedDtbFiles);
        return new CardFacts(model.DisplayName, panel?.DisplayName ?? NotMatched, memory);
    }

    public static string Bootloader(CardState state)
    {
        if (state.BootloaderMatched && state.BootloaderName == ImageBootloader.KindName(MemoryKind.Ddr3))
        {
            return "Bootloader: " + ImageBootloader.DisplayName(MemoryKind.Ddr3) + " (" + state.BootloaderSha256 + ")";
        }

        if (state.BootloaderMatched && state.BootloaderName == ImageBootloader.KindName(MemoryKind.Ddr4))
        {
            return "Bootloader: " + ImageBootloader.DisplayName(MemoryKind.Ddr4) + " (" + state.BootloaderSha256 + ")";
        }

        return "Bootloader: " + NotMatched + " (" + state.BootloaderSha256 + ")";
    }

    public static string Overlay(CardState state)
    {
        string name = ImageBootloader.DisplayName(MemoryKind.Ddr3) + " overlay line: ";
        return name + (state.OverlayPresent ? "present" : "absent");
    }

    public static string Dtb(CardState state)
    {
        if (state.DtbImageMissing)
        {
            return "dtb.img: missing";
        }

        if (state.MatchedDtbFiles.Count == 0)
        {
            return "dtb.img: not matched";
        }

        return "dtb.img: " + string.Join(", ", state.MatchedDtbFiles);
    }

    private static string MemoryLine(CardState state)
    {
        if (state.BootloaderMatched && state.BootloaderName == ImageBootloader.KindName(MemoryKind.Ddr3))
        {
            return ImageBootloader.DisplayName(MemoryKind.Ddr3);
        }

        if (state.BootloaderMatched && state.BootloaderName == ImageBootloader.KindName(MemoryKind.Ddr4))
        {
            return ImageBootloader.DisplayName(MemoryKind.Ddr4);
        }

        return NotMatched;
    }
}
