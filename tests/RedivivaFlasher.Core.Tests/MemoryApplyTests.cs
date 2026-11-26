// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class MemoryApplyTests
{
    [Fact]
    public void Ddr3_apply_writes_the_card_bootloader_and_adds_the_overlay()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true);

        using (var card = CardSession.Open(disk))
        {
            card.Apply(MemoryKind.Ddr3, SyntheticCard.ProDtbName);
            card.Apply(MemoryKind.Ddr3, SyntheticCard.ProDtbName);
        }

        Assert.Equal(SyntheticCard.Ddr3Bootloader, BootloaderRegion.ReadTrimmed(disk));
        using var check = CardSession.Open(disk);
        Assert.True(check.Inspect().OverlayPresent);
    }

    [Fact]
    public void Ddr4_apply_writes_the_card_bootloader_and_removes_the_overlay()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr3, includeDtbImage: true);

        using (var card = CardSession.Open(disk))
        {
            card.Apply(MemoryKind.Ddr4, SyntheticCard.ProDtbName);
            card.Apply(MemoryKind.Ddr4, SyntheticCard.ProDtbName);
        }

        Assert.Equal(SyntheticCard.Ddr4Bootloader, BootloaderRegion.ReadTrimmed(disk));
        using var check = CardSession.Open(disk);
        Assert.False(check.Inspect().OverlayPresent);
    }

    [Fact]
    public void A_card_without_a_bootloader_directory_is_left_unchanged()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeBootloaders: false);
        byte[] before = BootloaderRegion.ReadTrimmed(disk);
        using var card = CardSession.Open(disk);

        Assert.False(card.HasBootloaderDirectory());
        var error = Assert.Throws<CardException>(() => card.ApplyMemory(MemoryKind.Ddr3));

        Assert.Equal(CardProblem.BootloaderMissing, error.Problem);
        Assert.Contains("Reading the DDR3 bootloader", error.Message, StringComparison.Ordinal);
        Assert.Equal(before, BootloaderRegion.ReadTrimmed(disk));
        Assert.False(card.Inspect().OverlayPresent);
    }
}
