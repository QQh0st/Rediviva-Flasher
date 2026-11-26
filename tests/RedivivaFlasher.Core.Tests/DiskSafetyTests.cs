// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Disk;

namespace RedivivaFlasher.Core.Tests;

public class DiskSafetyTests
{
    [Fact]
    public void A_removable_card_can_be_listed_and_written()
    {
        var disk = Card("Generic Flash Disk", 32_000_000_000);

        Assert.True(DiskSafety.CheckList(disk).Allowed);

        var decision = DiskSafety.CheckWrite(disk, Auth(disk, DiskSafety.ConfirmPhrase));
        Assert.True(decision.Allowed);
    }

    [Fact]
    public void A_fixed_disk_is_refused()
    {
        var disk = Card("Internal", 512_000_000_000, removable: false, fixedDisk: true);

        Assert.False(DiskSafety.CheckList(disk).Allowed);
        Assert.Throws<DiskSafetyException>(() => DiskSafety.EnsureCanWrite(disk, Auth(disk, "Internal")));
    }

    [Fact]
    public void The_system_disk_is_refused_even_when_it_looks_removable()
    {
        var disk = Card("Windows Disk", 256_000_000_000, system: true);

        var decision = DiskSafety.CheckList(disk);
        Assert.False(decision.Allowed);
        Assert.Equal("This disk is the system disk.", decision.Reason);
    }

    [Fact]
    public void The_confirm_phrase_ignores_case_and_surrounding_space()
    {
        var disk = Card("Generic Flash Disk", 16_000_000_000);

        var wrong = DiskSafety.CheckWrite(disk, Auth(disk, "Generic Flash Disk"));
        Assert.Equal("Type the confirm phrase to erase this disk.", wrong.Reason);

        var padded = DiskSafety.CheckWrite(disk, Auth(disk, "  Yeah Man, I Wanna Do It  "));
        Assert.True(padded.Allowed);
    }

    [Fact]
    public void A_confirmation_for_one_disk_does_not_cover_another()
    {
        var disk = Card("Generic Flash Disk", 16_000_000_000);
        var forged = new WriteAuthorization
        {
            DiskId = @"\\.\PHYSICALDRIVE9",
            TypedName = DiskSafety.ConfirmPhrase
        };

        var decision = DiskSafety.CheckWrite(disk, forged);
        Assert.Equal("The confirmation is for a different disk.", decision.Reason);
    }

    [Fact]
    public void A_disk_over_512_gb_needs_the_extra_confirmation()
    {
        long justOver = ImageLayout.LargeDiskBytes + 1;
        var disk = Card("Big Card", justOver);

        Assert.True(DiskSafety.CheckList(disk).Allowed);
        Assert.True(disk.NeedsLargeDiskConfirmation);

        var refused = DiskSafety.CheckWrite(disk, Auth(disk, DiskSafety.ConfirmPhrase));
        Assert.Equal("This disk is larger than 512 GB and was not confirmed.", refused.Reason);

        var allowed = DiskSafety.CheckWrite(disk, Auth(disk, DiskSafety.ConfirmPhrase, large: true));
        Assert.True(allowed.Allowed);
    }

    [Fact]
    public void A_repair_write_does_not_need_the_confirm_phrase()
    {
        var disk = Card("Generic Flash Disk", 16_000_000_000);
        var repair = new WriteAuthorization
        {
            DiskId = disk.Id,
            TypedName = "",
            RequirePhrase = false
        };

        Assert.True(DiskSafety.CheckWrite(disk, repair).Allowed);

        var otherDisk = new WriteAuthorization
        {
            DiskId = @"\\.\PHYSICALDRIVE9",
            TypedName = "",
            RequirePhrase = false
        };
        Assert.Equal("The confirmation is for a different disk.", DiskSafety.CheckWrite(disk, otherDisk).Reason);
    }

    [Fact]
    public void A_disk_of_exactly_512_gb_does_not_need_the_extra_confirmation()
    {
        var disk = Card("Exact", ImageLayout.LargeDiskBytes);

        Assert.False(disk.NeedsLargeDiskConfirmation);
        Assert.True(DiskSafety.CheckWrite(disk, Auth(disk, DiskSafety.ConfirmPhrase)).Allowed);
        Assert.Equal("512 GB", disk.SizeText);
    }

    private static DiskInfo Card(string name, long size, bool removable = true, bool system = false, bool fixedDisk = false)
    {
        return new DiskInfo
        {
            Id = @"\\.\PHYSICALDRIVE2",
            Name = name,
            SizeBytes = size,
            IsRemovable = removable,
            IsSystemDisk = system,
            IsFixed = fixedDisk
        };
    }

    private static WriteAuthorization Auth(DiskInfo disk, string typed, bool large = false)
    {
        return new WriteAuthorization
        {
            DiskId = disk.Id,
            TypedName = typed,
            LargeDiskConfirmed = large
        };
    }
}
