// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>Why a card was refused. The window turns these into the sentences in the design.</summary>
public enum CardProblem
{
    /// <summary>No MBR partition at 16 MiB, or the FAT label is not REDIVIVA.</summary>
    NotARedivivaCard,

    /// <summary>device_trees does not contain the file the user chose.</summary>
    DeviceTreeMissing,

    /// <summary>extlinux/extlinux.conf is not on the boot partition.</summary>
    BootEntryMissing,

    /// <summary>The bootloader file is larger than the gap before the FAT partition.</summary>
    BootloaderTooLarge,

    /// <summary>The FAT partition has no bootloader file for the memory the user picked.</summary>
    BootloaderMissing,

    /// <summary>The bytes read back from 8 KiB do not match the file that was written.</summary>
    BootloaderMismatch,

    /// <summary>The overlay line read back does not match the memory the user picked.</summary>
    OverlayMismatch,

    /// <summary>dtb.img read back after the copy does not match the device tree that was written.</summary>
    DeviceTreeMismatch
}

/// <summary>A card operation stopped before it changed the card, unless the message says otherwise.</summary>
public sealed class CardException : Exception
{
    public CardException(CardProblem problem, string message)
        : base(message)
    {
        Problem = problem;
    }

    public CardProblem Problem { get; }
}
