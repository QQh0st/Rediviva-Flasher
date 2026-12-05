// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using DiscUtils.Fat;
using DiscUtils.Streams;
using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Devices;
using RedivivaFlasher.Core.Disk;
using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class RepairWizardTests
{
    [Fact]
    public void No_power_offers_the_other_memory_and_both_when_it_cannot_tell()
    {
        var fromDdr4 = RepairGate.Offer("DDR4");
        Assert.Equal([MemoryKind.Ddr3], fromDdr4.Choices);
        Assert.Equal(MemoryKind.Ddr3, fromDdr4.Preselected);

        var fromDdr3 = RepairGate.Offer("DDR3");
        Assert.Equal([MemoryKind.Ddr4], fromDdr3.Choices);
        Assert.Equal(MemoryKind.Ddr4, fromDdr3.Preselected);

        var unknown = RepairGate.Offer(null);
        Assert.Equal([MemoryKind.Ddr3, MemoryKind.Ddr4], unknown.Choices);
        Assert.Null(unknown.Preselected);

        var unmatched = RepairGate.Offer("nope");
        Assert.Equal([MemoryKind.Ddr3, MemoryKind.Ddr4], unmatched.Choices);
        Assert.Null(unmatched.Preselected);
    }

    [Fact]
    public void A_dtb_shared_by_a_board_pair_preselects_no_model()
    {
        var catalog = DeviceCatalog.LoadFile(Path.Combine(AppContext.BaseDirectory, "devices.json"));
        int pairs = 0;
        foreach (var model in catalog.Models)
        {
            if (model.PairWith is null)
            {
                continue;
            }

            var partner = catalog.Find(model.PairWith);
            Assert.NotNull(partner);
            if (string.CompareOrdinal(model.Id, partner.Id) > 0)
            {
                continue;
            }

            pairs++;
            var shared = new[] { model.Panels[0].Dtb, partner.Panels[0].Dtb };
            Assert.Null(RepairChoice.PreselectedModel(catalog, shared));
        }

        Assert.Equal(3, pairs);

        var pro = catalog.Find("rg35xx-pro")!;
        var selected = RepairChoice.PreselectedModel(catalog, [pro.Panels[0].Dtb]);
        Assert.Same(pro, selected);
        Assert.Equal("original", RepairChoice.PreselectedPanel(selected!, [pro.Panels[0].Dtb])!.Id);

        var plus = catalog.Find("rg35xx-plus")!;
        string rev6 = plus.FindPanel("rev6")!.Dtb;
        var plusMatch = RepairChoice.PreselectedModel(catalog, [rev6]);
        Assert.Same(plus, plusMatch);
        Assert.Equal("rev6", RepairChoice.PreselectedPanel(plusMatch!, [rev6])!.Id);
    }

    [Fact]
    public void The_memory_only_path_never_changes_dtb_img()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true);
        byte[] dtb = ReadFatFile(disk, "dtb.img");
        var writes = RepairPlan.Resolve(
            RepairSymptom.NoPower,
            MemoryKind.Ddr3,
            unsure: false,
            dtbFile: SyntheticCard.HDtbName,
            detectedMemory: "DDR4",
            matchedDtbFiles: [SyntheticCard.ProDtbName]);

        Assert.False(RepairChoice.ChangesScreen(RepairSymptom.NoPower));
        Assert.True(RepairChoice.ChangesMemory(RepairSymptom.NoPower));
        Assert.Null(writes.DtbFile);
        Assert.Equal(MemoryKind.Ddr3, writes.Memory);

        using (var card = CardSession.Open(disk))
        {
            RepairPlan.Apply(card, writes, externalBootloader: null);
        }

        Assert.Equal(dtb, ReadFatFile(disk, "dtb.img"));
        Assert.Equal(SyntheticCard.Ddr3Bootloader, BootloaderRegion.ReadTrimmed(disk));
        using var check = CardSession.Open(disk);
        Assert.True(check.Inspect().OverlayPresent);
    }

    [Fact]
    public void A_chosen_bootloader_file_on_the_memory_path_still_leaves_dtb_img()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true, includeBootloaders: false);
        byte[] dtb = ReadFatFile(disk, "dtb.img");
        var writes = RepairPlan.Resolve(
            RepairSymptom.NoPower,
            MemoryKind.Ddr3,
            unsure: false,
            dtbFile: SyntheticCard.HDtbName,
            detectedMemory: "DDR4",
            matchedDtbFiles: [SyntheticCard.ProDtbName]);

        using (var card = CardSession.Open(disk))
        {
            RepairPlan.Apply(card, writes, SyntheticCard.Ddr3Bootloader);
        }

        Assert.Equal(dtb, ReadFatFile(disk, "dtb.img"));
        Assert.Equal(SyntheticCard.Ddr3Bootloader, BootloaderRegion.ReadTrimmed(disk));
        using var check = CardSession.Open(disk);
        Assert.True(check.Inspect().OverlayPresent);
    }

    [Theory]
    [InlineData(RepairSymptom.BadScreen)]
    [InlineData(RepairSymptom.WrongButtons)]
    public void Screen_only_paths_leave_the_bootloader_and_the_overlay(RepairSymptom symptom)
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr3, includeDtbImage: true);
        byte[] bootloader = ReadRange(disk, ImageLayout.BootloaderOffset, ImageLayout.FatPartitionOffset - ImageLayout.BootloaderOffset);
        byte[] extlinux = ReadFatFile(disk, @"extlinux\extlinux.conf");
        var writes = RepairPlan.Resolve(
            symptom,
            MemoryKind.Ddr4,
            unsure: false,
            dtbFile: SyntheticCard.HDtbName,
            detectedMemory: "DDR3",
            matchedDtbFiles: [SyntheticCard.ProDtbName]);

        Assert.True(RepairChoice.ChangesScreen(symptom));
        Assert.False(RepairChoice.ChangesMemory(symptom));
        Assert.Null(writes.Memory);
        Assert.Equal(SyntheticCard.HDtbName, writes.DtbFile);

        using (var card = CardSession.Open(disk))
        {
            RepairPlan.Apply(card, writes, SyntheticCard.Ddr4Bootloader);
        }

        Assert.True(
            bootloader.AsSpan().SequenceEqual(ReadRange(disk, ImageLayout.BootloaderOffset, bootloader.Length)),
            "The bootloader bytes changed.");
        Assert.Equal(extlinux, ReadFatFile(disk, @"extlinux\extlinux.conf"));
        Assert.Equal(SyntheticCard.HDtb, ReadFatFile(disk, "dtb.img"));
    }

    [Fact]
    public void Move_applies_ddr3_and_the_screen_in_one_pass()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true);
        var writes = RepairPlan.Resolve(
            RepairSymptom.Move,
            MemoryKind.Ddr3,
            unsure: false,
            dtbFile: SyntheticCard.HDtbName,
            detectedMemory: "DDR4",
            matchedDtbFiles: [SyntheticCard.ProDtbName]);

        Assert.True(RepairChoice.ChangesMemory(RepairSymptom.Move));
        Assert.True(RepairChoice.ChangesScreen(RepairSymptom.Move));
        Assert.Equal(MemoryKind.Ddr3, writes.Memory);
        Assert.Equal(SyntheticCard.HDtbName, writes.DtbFile);

        using (var card = CardSession.Open(disk))
        {
            RepairPlan.Apply(card, writes, externalBootloader: null);
        }

        Assert.Equal(SyntheticCard.Ddr3Bootloader, BootloaderRegion.ReadTrimmed(disk));
        Assert.Equal(SyntheticCard.HDtb, ReadFatFile(disk, "dtb.img"));
        using var check = CardSession.Open(disk);
        Assert.True(check.Inspect().OverlayPresent);
    }

    [Fact]
    public void Move_not_sure_defaults_to_ddr4_and_still_sets_the_screen()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr3, includeDtbImage: true);
        var writes = RepairPlan.Resolve(
            RepairSymptom.Move,
            memory: null,
            unsure: true,
            dtbFile: SyntheticCard.HDtbName,
            detectedMemory: "DDR3",
            matchedDtbFiles: [SyntheticCard.ProDtbName]);

        Assert.Equal(MemoryKind.Ddr4, writes.Memory);
        Assert.Equal(SyntheticCard.HDtbName, writes.DtbFile);

        using (var card = CardSession.Open(disk))
        {
            RepairPlan.Apply(card, writes, externalBootloader: null);
        }

        Assert.Equal(SyntheticCard.Ddr4Bootloader, BootloaderRegion.ReadTrimmed(disk));
        Assert.Equal(SyntheticCard.HDtb, ReadFatFile(disk, "dtb.img"));
        using var check = CardSession.Open(disk);
        Assert.False(check.Inspect().OverlayPresent);
    }

    [Fact]
    public void A_different_symptom_clears_the_handheld_panel_and_memory()
    {
        var screen = new RepairSelection(
            RepairSymptom.BadScreen,
            "rg35xx-h",
            "rev6",
            MemoryKind.Ddr3,
            Unsure: true);

        Assert.Equal(screen, RepairSelection.Choose(screen, RepairSymptom.BadScreen));

        var moved = RepairSelection.Choose(screen, RepairSymptom.Move);
        Assert.Equal(RepairSymptom.Move, moved.Symptom);
        Assert.Null(moved.ModelId);
        Assert.Null(moved.PanelId);
        Assert.Null(moved.Memory);
        Assert.False(moved.Unsure);

        var power = RepairSelection.Choose(screen, RepairSymptom.NoPower);
        Assert.Equal(RepairSymptom.NoPower, power.Symptom);
        Assert.Null(power.ModelId);
        Assert.Null(power.PanelId);
        Assert.Null(power.Memory);

        var buttons = RepairSelection.Choose(screen, RepairSymptom.WrongButtons);
        Assert.Null(buttons.ModelId);
        Assert.Null(buttons.PanelId);
        Assert.Null(buttons.Memory);
    }

    [Fact]
    public void Plain_readout_uses_the_confirm_rows()
    {
        var catalog = DeviceCatalog.LoadFile(Path.Combine(AppContext.BaseDirectory, "devices.json"));
        var pro = catalog.Find("rg35xx-pro")!;
        var matched = new CardState(
            "DDR4",
            "abc",
            BootloaderMatched: true,
            OverlayPresent: false,
            DtbImageMissing: false,
            MatchedDtbFiles: [pro.Panels[0].Dtb],
            DeviceTreeFiles: [pro.Panels[0].Dtb]);

        var facts = CardReadout.Facts(catalog, matched);
        Assert.Equal(pro.DisplayName, facts.Handheld);
        Assert.Equal(pro.Panels[0].DisplayName, facts.Panel);
        Assert.Equal("DDR4", facts.Memory);
        Assert.Equal("Bootloader: DDR4 (abc)", CardReadout.Bootloader(matched));

        var ddr3 = matched with { BootloaderName = "DDR3", OverlayPresent = true };
        Assert.Equal("LPDDR3/DDR3", CardReadout.Facts(catalog, ddr3).Memory);
        Assert.Equal("Bootloader: LPDDR3/DDR3 (abc)", CardReadout.Bootloader(ddr3));
        Assert.Equal("LPDDR3/DDR3 overlay line: present", CardReadout.Overlay(ddr3));

        var partner = catalog.Find("rg35xx-h")!;
        var shared = matched with
        {
            MatchedDtbFiles = [pro.Panels[0].Dtb, partner.Panels[0].Dtb]
        };
        var pair = CardReadout.Facts(catalog, shared);
        Assert.Equal(CardReadout.NotMatched, pair.Handheld);
        Assert.Equal(CardReadout.NotMatched, pair.Panel);

        var missing = matched with { DtbImageMissing = true, MatchedDtbFiles = [] };
        var gone = CardReadout.Facts(catalog, missing);
        Assert.Equal(CardReadout.Missing, gone.Handheld);
        Assert.Equal(CardReadout.Missing, gone.Panel);
        Assert.Equal("DDR4", gone.Memory);
    }

    [Fact]
    public void Choice_summary_is_the_size_and_the_drive()
    {
        var disk = new DiskInfo
        {
            Id = @"\\.\PHYSICALDRIVE4",
            Name = "Generic USB SD Reader",
            SizeBytes = 61_900_000_000,
            IsRemovable = true,
            IsSystemDisk = false,
            IsFixed = false
        };

        Assert.Equal("61.9 GB, PHYSICALDRIVE4", disk.ChoiceSummary);
        Assert.DoesNotContain(disk.Name, disk.ChoiceSummary, StringComparison.Ordinal);
    }

    private static byte[] ReadRange(Stream disk, long offset, int count)
    {
        var buffer = new byte[count];
        disk.Position = offset;
        disk.ReadExactly(buffer);
        return buffer;
    }

    private static byte[] ReadFatFile(Stream disk, string fatPath)
    {
        var partition = new byte[SyntheticCard.FatSectors * 512];
        disk.Position = ImageLayout.FatPartitionOffset;
        disk.ReadExactly(partition);
        using var slice = new MemoryStream(partition);
        using var fat = new FatFileSystem(slice, Ownership.None);
        using var file = fat.OpenFile(fatPath, FileMode.Open, FileAccess.Read);
        using var memory = new MemoryStream();
        file.CopyTo(memory);
        return memory.ToArray();
    }
}
