// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Devices;
using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class RepairTests
{
    [Fact]
    public void Other_panel_is_the_one_not_selected()
    {
        var catalog = DeviceCatalog.LoadFile(Path.Combine(AppContext.BaseDirectory, "devices.json"));
        var plus = catalog.Find("rg35xx-plus")!;
        var pro = catalog.Find("rg35xx-pro")!;

        Assert.Equal("rev6", RepairChoice.OtherPanel(plus, "original")!.Id);
        Assert.Equal("original", RepairChoice.OtherPanel(plus, "rev6")!.Id);
        Assert.Null(RepairChoice.OtherPanel(pro, "original"));
    }

    [Fact]
    public void Partner_keeps_the_panel_family_and_falls_back_to_original()
    {
        var catalog = DeviceCatalog.LoadFile(Path.Combine(AppContext.BaseDirectory, "devices.json"));
        var plus = catalog.Find("rg35xx-plus")!;
        var handheld = catalog.Partner(plus)!;
        var pro = catalog.Find("rg35xx-pro")!;
        var h = catalog.Partner(pro)!;

        Assert.Equal("rg28xx", handheld.Id);
        Assert.Equal("original", RepairChoice.MatchFamily(handheld, "rev6").Id);
        Assert.Equal("rev6", RepairChoice.MatchFamily(h, "rev6").Id);
        Assert.Null(catalog.Partner(catalog.Find("rg35xx-sp")!));
        Assert.Null(catalog.Partner(catalog.Find("rg35xx-2024")!));
    }

    [Fact]
    public void Gzip_image_yields_the_bootloader_at_8_kib()
    {
        using var card = SyntheticCard.Create(MemoryKind.Ddr3, includeDtbImage: true);
        using var gzip = SyntheticCard.Gzip(card.ToArray());

        var bootloader = BootloaderRegion.ReadTrimmedFromGzip(gzip);

        Assert.Equal(SyntheticCard.Ddr3Bootloader, bootloader);
        Assert.Equal(MemoryKind.Ddr3, ImageBootloader.KindFromFileName("H700-DDR3.img.gz"));
        Assert.Null(ImageBootloader.KindFromFileName("renamed-image.img.gz"));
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
        Assert.Equal(SyntheticCard.ProDtbName, state.MatchedDtbFile);
        Assert.Equal("Bootloader: DDR3 (" + state.BootloaderSha256 + ")", CardReadout.Bootloader(state));
        Assert.Equal("DDR3 overlay line: present", CardReadout.Overlay(state));
        Assert.Equal("dtb.img: " + SyntheticCard.ProDtbName, CardReadout.Dtb(state));
    }

    [Fact]
    public void Readout_names_a_missing_tree_and_an_unknown_bootloader()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4);
        using var card = CardSession.Open(disk);
        var state = card.Inspect([]);

        Assert.StartsWith("Bootloader: not matched (", CardReadout.Bootloader(state));
        Assert.Equal("DDR3 overlay line: absent", CardReadout.Overlay(state));
        Assert.Equal("dtb.img: missing", CardReadout.Dtb(state));
    }
}
