// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// The three lines under "What this card has now". The words are fixed in the design.
/// </summary>
public static class CardReadout
{
    public static string Bootloader(CardState state)
    {
        if (state.BootloaderMatched && state.BootloaderName is "DDR3" or "DDR4")
        {
            return "Bootloader: " + state.BootloaderName + " (" + state.BootloaderSha256 + ")";
        }

        return "Bootloader: not matched (" + state.BootloaderSha256 + ")";
    }

    public static string Overlay(CardState state)
    {
        return state.OverlayPresent ? "DDR3 overlay line: present" : "DDR3 overlay line: absent";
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
}
