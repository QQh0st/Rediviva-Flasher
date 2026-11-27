// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class RepairGateTests
{
    [Fact]
    public void Switch_is_enabled_for_an_unmatched_bootloader()
    {
        Assert.True(RepairGate.CanSwitchMemory(
            diskSelected: true,
            memorySelected: true,
            match: CardMemoryMatch.Unmatched));
    }

    [Fact]
    public void Switch_is_enabled_when_the_card_has_the_other_memory()
    {
        Assert.Equal(CardMemoryMatch.Opposite, RepairGate.Match(MemoryKind.Ddr4, "DDR3"));
        Assert.True(RepairGate.CanSwitchMemory(
            diskSelected: true,
            memorySelected: true,
            match: CardMemoryMatch.Opposite));
        Assert.Null(RepairGate.AlreadyApplied(MemoryKind.Ddr4, "DDR3"));
    }

    [Fact]
    public void A_card_that_already_has_the_target_says_so_and_stays_enabled()
    {
        Assert.Equal(CardMemoryMatch.Same, RepairGate.Match(MemoryKind.Ddr4, "DDR4"));
        Assert.True(RepairGate.CanSwitchMemory(
            diskSelected: true,
            memorySelected: true,
            match: CardMemoryMatch.Same));
        Assert.Equal(
            "This card already has the DDR4 bootloader.",
            RepairGate.AlreadyApplied(MemoryKind.Ddr4, "DDR4"));
        Assert.Equal(
            "This card already has the DDR3 bootloader.",
            RepairGate.AlreadyApplied(MemoryKind.Ddr3, "DDR3"));
    }

    [Fact]
    public void Switch_needs_a_disk_and_a_memory()
    {
        Assert.False(RepairGate.CanSwitchMemory(false, true, CardMemoryMatch.Unmatched));
        Assert.False(RepairGate.CanSwitchMemory(true, false, CardMemoryMatch.Opposite));
    }
}
