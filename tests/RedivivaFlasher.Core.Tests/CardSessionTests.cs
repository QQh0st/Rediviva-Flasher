// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class CardSessionTests
{
    [Fact]
    public void A_fresh_ddr4_card_has_no_overlay_and_no_dtb_img()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4);
        using var card = CardSession.Open(disk);

        var state = card.Inspect(References());

        Assert.Equal("DDR4", state.BootloaderName);
        Assert.True(state.BootloaderMatched);
        Assert.Equal(Hashing.Sha256(SyntheticCard.Ddr4Bootloader), state.BootloaderSha256);
        Assert.False(state.OverlayPresent);
        Assert.True(state.DtbImageMissing);
        Assert.Null(state.MatchedDtbFile);
    }

    [Fact]
    public void Apply_writes_the_bootloader_the_overlay_and_dtb_img()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4);
        using var card = CardSession.Open(disk);

        card.Apply(SyntheticCard.Ddr3Bootloader, MemoryKind.Ddr3, SyntheticCard.ProDtbName);

        var state = card.Inspect(References());
        Assert.Equal("DDR3", state.BootloaderName);
        Assert.True(state.OverlayPresent);
        Assert.False(state.DtbImageMissing);
        Assert.Equal(SyntheticCard.ProDtbName, state.MatchedDtbFile);
    }

    [Fact]
    public void Switching_to_a_shorter_bootloader_zeros_the_old_tail()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr3);
        using var card = CardSession.Open(disk);

        card.Apply(SyntheticCard.Ddr4Bootloader, MemoryKind.Ddr4, SyntheticCard.HDtbName);

        var onDisk = new byte[SyntheticCard.Ddr3Bootloader.Length];
        disk.Position = RedivivaFlasher.Core.ImageLayout.BootloaderOffset;
        disk.ReadExactly(onDisk);

        Assert.True(onDisk.AsSpan(0, SyntheticCard.Ddr4Bootloader.Length).SequenceEqual(SyntheticCard.Ddr4Bootloader));
        Assert.All(onDisk.AsSpan(SyntheticCard.Ddr4Bootloader.Length).ToArray(), value => Assert.Equal(0, value));

        var state = card.Inspect(References());
        Assert.Equal("DDR4", state.BootloaderName);
        Assert.False(state.OverlayPresent);
        Assert.Equal(SyntheticCard.HDtbName, state.MatchedDtbFile);
    }

    [Fact]
    public void A_longer_reference_that_only_adds_zeros_still_matches()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4);
        var withTrailingZeros = SyntheticCard.Ddr4Bootloader.Concat(new byte[] { 0, 0, 0 }).ToArray();
        var references = new[]
        {
            new BootloaderReference("DDR4", SyntheticCard.Ddr4Bootloader),
            new BootloaderReference("DDR4-file", withTrailingZeros)
        };

        using var card = CardSession.Open(disk);
        var state = card.Inspect(references);

        Assert.Equal("DDR4-file", state.BootloaderName);
        Assert.Equal(Hashing.Sha256(withTrailingZeros), state.BootloaderSha256);
    }

    [Fact]
    public void Apply_refuses_a_missing_device_tree_without_changing_the_bootloader()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4);
        byte[] before = BootloaderRegion.ReadTrimmed(disk);
        using var card = CardSession.Open(disk);

        var error = Assert.Throws<CardException>(() =>
            card.Apply(SyntheticCard.Ddr3Bootloader, MemoryKind.Ddr3, "missing.dtb"));

        Assert.Equal(CardProblem.DeviceTreeMissing, error.Problem);
        Assert.Equal(before, BootloaderRegion.ReadTrimmed(disk));
    }

    [Fact]
    public void A_partition_that_does_not_start_at_16_mib_is_refused()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, startLba: 2048);

        var error = Assert.Throws<CardException>(() => CardSession.Open(disk));
        Assert.Equal(CardProblem.NotARedivivaCard, error.Problem);
    }

    [Fact]
    public void A_fat_label_other_than_rediviva_is_refused()
    {
        using var storage = SyntheticCard.Create(MemoryKind.Ddr4, label: "STORAGE");
        using var oldName = SyntheticCard.Create(MemoryKind.Ddr4, label: "ROCKNIX");

        Assert.Equal(CardProblem.NotARedivivaCard, Assert.Throws<CardException>(() => CardSession.Open(storage)).Problem);
        Assert.Equal(CardProblem.NotARedivivaCard, Assert.Throws<CardException>(() => CardSession.Open(oldName)).Problem);

        using var current = SyntheticCard.Create(MemoryKind.Ddr4, label: "REDIVIVA");
        using var card = CardSession.Open(current);
        Assert.NotNull(card);
    }

    [Fact]
    public void An_unmatched_bootloader_reports_the_trimmed_hash()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr3);
        using var card = CardSession.Open(disk);

        var state = card.Inspect([]);

        Assert.False(state.BootloaderMatched);
        Assert.Null(state.BootloaderName);
        Assert.Equal(Hashing.Sha256(SyntheticCard.Ddr3Bootloader), state.BootloaderSha256);
    }

    private static IReadOnlyList<BootloaderReference> References()
    {
        return
        [
            new BootloaderReference("DDR3", SyntheticCard.Ddr3Bootloader),
            new BootloaderReference("DDR4", SyntheticCard.Ddr4Bootloader)
        ];
    }
}
