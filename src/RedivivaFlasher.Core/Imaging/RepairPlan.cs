// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Devices;

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// The writes a repair will make. A null memory leaves the bootloader and the
/// overlay line alone. A null device tree leaves dtb.img alone.
/// </summary>
public sealed record RepairWrites(MemoryKind? Memory, string? DtbFile)
{
    public bool Any => Memory is not null || !string.IsNullOrEmpty(DtbFile);
}

/// <summary>
/// Turns a symptom and the choices on screen into the writes that symptom
/// allows, then performs them. A memory-only path drops the device tree even
/// if one was passed. A screen-only path drops the memory. "Not sure" on the
/// move path is DDR4. Memory is written and checked before dtb.img is copied.
/// </summary>
public static class RepairPlan
{
    public static RepairWrites Resolve(
        RepairSymptom symptom,
        MemoryKind? memory,
        bool unsure,
        string? dtbFile,
        string? detectedMemory,
        IReadOnlyList<string> matchedDtbFiles)
    {
        MemoryKind? writeMemory = null;
        if (RepairChoice.ChangesMemory(symptom))
        {
            MemoryKind? chosen = unsure ? MemoryKind.Ddr4 : memory;
            if (chosen is not null && RepairSwitch.MemoryDiffers(chosen, detectedMemory))
            {
                writeMemory = chosen;
            }
        }

        string? writeDtb = null;
        if (RepairChoice.ChangesScreen(symptom) && RepairSwitch.ScreenDiffers(dtbFile, matchedDtbFiles))
        {
            writeDtb = dtbFile;
        }

        return new RepairWrites(writeMemory, writeDtb);
    }

    /// <summary>
    /// Applies <paramref name="writes"/>. When the card has no bootloader
    /// directory, <paramref name="externalBootloader"/> is the file the person
    /// chose for the memory write. A screen-only plan never reads it.
    /// </summary>
    public static void Apply(CardSession card, RepairWrites writes, byte[]? externalBootloader)
    {
        if (writes.Memory is MemoryKind memory)
        {
            if (card.HasBootloaderDirectory())
            {
                card.ApplyMemory(memory);
            }
            else if (externalBootloader is not null)
            {
                card.WriteBootloader(externalBootloader);
                card.SetOverlay(memory == MemoryKind.Ddr3);
                card.VerifyMemory(memory, externalBootloader);
            }
            else
            {
                throw new CardException(
                    CardProblem.BootloaderMissing,
                    "The boot partition has no bootloader directory.");
            }
        }

        if (!string.IsNullOrEmpty(writes.DtbFile))
        {
            card.CopyDtb(writes.DtbFile);
        }
    }
}
