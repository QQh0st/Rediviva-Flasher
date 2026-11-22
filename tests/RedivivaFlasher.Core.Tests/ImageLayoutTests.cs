// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core;

namespace RedivivaFlasher.Core.Tests;

/// <summary>
/// Locks the card offsets the rest of the program relies on.
/// </summary>
public class ImageLayoutTests
{
    [Fact]
    public void Bootloader_sits_at_8_kib()
    {
        Assert.Equal(8192, ImageLayout.BootloaderOffset);
    }

    [Fact]
    public void Fat_partition_starts_at_16_mib()
    {
        Assert.Equal(16 * 1024 * 1024, ImageLayout.FatPartitionOffset);
    }

    [Fact]
    public void Large_disk_threshold_is_512_decimal_gigabytes()
    {
        Assert.Equal(512_000_000_000L, ImageLayout.LargeDiskBytes);
    }
}
