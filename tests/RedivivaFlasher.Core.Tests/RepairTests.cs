// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class RepairTests
{
    [Fact]
    public void Gzip_image_yields_the_bootloader_at_8_kib()
    {
        using var card = SyntheticCard.Create(MemoryKind.Ddr3, includeDtbImage: true);
        using var gzip = SyntheticCard.Gzip(card.ToArray());

        var bootloader = BootloaderRegion.ReadTrimmedFromGzip(gzip);

        Assert.Equal(SyntheticCard.Ddr3Bootloader, bootloader);
    }

    [Fact]
    public void Switching_memory_keeps_dtb_img()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true);
        using var card = CardSession.Open(disk);
        Assert.True(card.HasBootEntry());

        card.WriteBootloader(SyntheticCard.Ddr3Bootloader);
        card.SetOverlay(true);

        var state = card.Inspect(
        [
            new BootloaderReference("DDR3", SyntheticCard.Ddr3Bootloader),
            new BootloaderReference("DDR4", SyntheticCard.Ddr4Bootloader)
        ]);

        Assert.Equal("DDR3", state.BootloaderName);
        Assert.True(state.BootloaderMatched);
        Assert.True(state.OverlayPresent);
        Assert.Equal(SyntheticCard.ProDtbName, Assert.Single(state.MatchedDtbFiles));
        Assert.Equal("Bootloader: LPDDR3/DDR3 (" + state.BootloaderSha256 + ")", CardReadout.Bootloader(state));
        Assert.Equal("LPDDR3/DDR3 overlay line: present", CardReadout.Overlay(state));
        Assert.Equal("dtb.img: " + SyntheticCard.ProDtbName, CardReadout.Dtb(state));
    }

    [Fact]
    public void Readout_names_a_missing_tree_and_an_unknown_bootloader()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeBootloaders: false);
        using var card = CardSession.Open(disk);
        var state = card.Inspect([]);

        Assert.StartsWith("Bootloader: not matched (", CardReadout.Bootloader(state));
        Assert.Equal("LPDDR3/DDR3 overlay line: absent", CardReadout.Overlay(state));
        Assert.Equal("dtb.img: missing", CardReadout.Dtb(state));
    }
}
