// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Text;
using DiscUtils.Fat;
using DiscUtils.Streams;
using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Devices;
using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class DeviceSwitchTests
{
    [Fact]
    public void The_device_tree_is_the_file_with_the_same_hash()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true);
        using var card = CardSession.Open(disk);

        var state = card.Inspect();

        Assert.Equal(SyntheticCard.ProDtbName, Assert.Single(state.MatchedDtbFiles));
        Assert.Contains(SyntheticCard.ProDtbName, state.DeviceTreeFiles);
        Assert.Contains(SyntheticCard.HDtbName, state.DeviceTreeFiles);
        Assert.Equal("dtb.img: " + SyntheticCard.ProDtbName, CardReadout.Dtb(state));
    }

    [Fact]
    public void An_unmatched_device_tree_is_named_and_does_not_block_a_change()
    {
        using var disk = SyntheticCard.Create(
            MemoryKind.Ddr4,
            includeDtbImage: true,
            dtbImage: Encoding.ASCII.GetBytes("not-a-known-tree"));
        using var card = CardSession.Open(disk);

        var state = card.Inspect();

        Assert.False(state.DtbImageMissing);
        Assert.Empty(state.MatchedDtbFiles);
        Assert.Equal("dtb.img: not matched", CardReadout.Dtb(state));
        Assert.Contains(SyntheticCard.ProDtbName, state.DeviceTreeFiles);
        Assert.True(RepairSwitch.ScreenDiffers(SyntheticCard.ProDtbName, state.MatchedDtbFiles));
        Assert.True(RepairSwitch.CanApply(diskSelected: true, memoryDiffers: false, screenDiffers: true));
    }

    [Fact]
    public void Two_files_with_the_same_hash_are_both_the_current_screen()
    {
        var same = Encoding.ASCII.GetBytes("same-tree-bytes-v1");
        using var disk = SyntheticCard.Create(
            MemoryKind.Ddr4,
            includeDtbImage: true,
            dtbImage: same,
            deviceTrees:
            [
                ("b-panel.dtb", same),
                ("a-panel.dtb", same)
            ]);
        using var card = CardSession.Open(disk);

        var state = card.Inspect();

        Assert.Equal(["a-panel.dtb", "b-panel.dtb"], state.MatchedDtbFiles);
        Assert.Equal("dtb.img: a-panel.dtb, b-panel.dtb", CardReadout.Dtb(state));
        Assert.False(RepairSwitch.ScreenDiffers("a-panel.dtb", state.MatchedDtbFiles));
        Assert.False(RepairSwitch.ScreenDiffers("b-panel.dtb", state.MatchedDtbFiles));
    }

    [Fact]
    public void Device_choices_use_the_catalog_name_and_fall_back_to_the_file()
    {
        using var disk = SyntheticCard.Create(
            MemoryKind.Ddr4,
            deviceTrees:
            [
                ("sun50i-h700-anbernic-rg35xx-plus.dtb", Encoding.ASCII.GetBytes("plus-original")),
                ("sun50i-h700-anbernic-rg35xx-plus-rev6-panel.dtb", Encoding.ASCII.GetBytes("plus-rev6")),
                ("not-in-the-catalog.dtb", Encoding.ASCII.GetBytes("custom-board"))
            ]);
        using var card = CardSession.Open(disk);
        var catalog = DeviceCatalog.LoadFile(Path.Combine(AppContext.BaseDirectory, "devices.json"));

        var choices = ScreenChoices.FromFiles(card.Inspect().DeviceTreeFiles, catalog);

        var plus = Assert.Single(choices, device => device.Key == "rg35xx-plus");
        Assert.Equal("RG35XX Plus", plus.DisplayName);
        Assert.Equal(["Original", "Rev6 panel"], plus.Panels.Select(panel => panel.DisplayName).ToArray());
        Assert.Equal(
            ["sun50i-h700-anbernic-rg35xx-plus.dtb", "sun50i-h700-anbernic-rg35xx-plus-rev6-panel.dtb"],
            plus.Panels.Select(panel => panel.DtbFileName).ToArray());
        Assert.DoesNotContain(choices, device => device.Key == "rg35xx-pro");

        var custom = Assert.Single(choices, device => device.DisplayName == "not-in-the-catalog.dtb");
        var only = Assert.Single(custom.Panels);
        Assert.Equal("not-in-the-catalog.dtb", only.DisplayName);
        Assert.Equal("not-in-the-catalog.dtb", only.DtbFileName);

        var unnamed = ScreenChoices.FromFiles(card.Inspect().DeviceTreeFiles, catalog: null);
        Assert.Equal(3, unnamed.Count);
        Assert.All(unnamed, device => Assert.Equal(device.DisplayName, Assert.Single(device.Panels).DisplayName));
    }

    [Fact]
    public void The_button_is_enabled_for_a_memory_only_change()
    {
        Assert.True(RepairSwitch.MemoryDiffers(MemoryKind.Ddr4, "DDR3"));
        Assert.False(RepairSwitch.ScreenDiffers("pro.dtb", ["pro.dtb"]));
        Assert.True(RepairSwitch.CanApply(diskSelected: true, memoryDiffers: true, screenDiffers: false));
        Assert.True(RepairSwitch.MemoryDiffers(MemoryKind.Ddr4, detectedName: null));
    }

    [Fact]
    public void The_button_is_enabled_for_a_screen_only_change()
    {
        Assert.False(RepairSwitch.MemoryDiffers(MemoryKind.Ddr4, "DDR4"));
        Assert.True(RepairSwitch.ScreenDiffers("h.dtb", ["pro.dtb"]));
        Assert.True(RepairSwitch.CanApply(diskSelected: true, memoryDiffers: false, screenDiffers: true));
    }

    [Fact]
    public void The_button_is_enabled_when_memory_and_screen_both_change()
    {
        Assert.True(RepairSwitch.MemoryDiffers(MemoryKind.Ddr3, "DDR4"));
        Assert.True(RepairSwitch.ScreenDiffers("h.dtb", ["pro.dtb"]));
        Assert.True(RepairSwitch.CanApply(diskSelected: true, memoryDiffers: true, screenDiffers: true));
    }

    [Fact]
    public void The_button_stays_off_when_the_card_already_matches_and_says_so()
    {
        Assert.False(RepairSwitch.MemoryDiffers(MemoryKind.Ddr3, "DDR3"));
        Assert.False(RepairSwitch.ScreenDiffers("pro.dtb", ["pro.dtb"]));
        Assert.False(RepairSwitch.CanApply(diskSelected: true, memoryDiffers: false, screenDiffers: false));
        Assert.False(RepairSwitch.CanApply(diskSelected: false, memoryDiffers: true, screenDiffers: true));
        Assert.Equal(
            "This card already has this memory and screen.",
            RepairSwitch.UnchangedNote(
                diskSelected: true,
                memoryDiffers: false,
                screenDiffers: false,
                memoryPicked: true,
                screenPicked: true));
        Assert.Equal(
            "This card already has this memory.",
            RepairSwitch.UnchangedNote(true, false, false, memoryPicked: true, screenPicked: false));
        Assert.Equal(
            "This card already has this screen.",
            RepairSwitch.UnchangedNote(true, false, false, memoryPicked: false, screenPicked: true));
        Assert.Null(RepairSwitch.UnchangedNote(true, true, false, true, true));
        Assert.Null(RepairSwitch.UnchangedNote(false, false, false, true, true));
        Assert.Null(RepairSwitch.UnchangedNote(true, false, false, false, false));
    }

    [Fact]
    public void A_screen_only_change_leaves_the_bootloader_and_the_overlay_bytes()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr3, includeDtbImage: true);
        byte[] bootloader = ReadRange(disk, ImageLayout.BootloaderOffset, ImageLayout.FatPartitionOffset - ImageLayout.BootloaderOffset);
        byte[] extlinux = ReadFatFile(disk, @"extlinux\extlinux.conf");

        using (var card = CardSession.Open(disk))
        {
            card.ApplySwitch(memory: null, SyntheticCard.HDtbName);
        }

        Assert.True(
            bootloader.AsSpan().SequenceEqual(ReadRange(disk, ImageLayout.BootloaderOffset, bootloader.Length)),
            "The bootloader bytes changed.");
        Assert.Equal(extlinux, ReadFatFile(disk, @"extlinux\extlinux.conf"));
        Assert.Equal(SyntheticCard.HDtb, ReadFatFile(disk, "dtb.img"));
    }

    [Fact]
    public void A_memory_only_change_leaves_dtb_img()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true);
        byte[] dtb = ReadFatFile(disk, "dtb.img");

        using (var card = CardSession.Open(disk))
        {
            card.ApplySwitch(MemoryKind.Ddr3, dtbFileName: null);
        }

        Assert.Equal(dtb, ReadFatFile(disk, "dtb.img"));
        Assert.Equal(SyntheticCard.Ddr3Bootloader, BootloaderRegion.ReadTrimmed(disk));
        using var check = CardSession.Open(disk);
        Assert.True(check.Inspect().OverlayPresent);
    }

    [Fact]
    public void A_failed_memory_step_does_not_copy_the_screen()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true, includeBootloaders: false);
        byte[] bootloader = ReadRange(disk, ImageLayout.BootloaderOffset, ImageLayout.FatPartitionOffset - ImageLayout.BootloaderOffset);
        byte[] extlinux = ReadFatFile(disk, @"extlinux\extlinux.conf");
        byte[] dtb = ReadFatFile(disk, "dtb.img");

        using var card = CardSession.Open(disk);
        var error = Assert.Throws<CardException>(() => card.ApplySwitch(MemoryKind.Ddr3, SyntheticCard.HDtbName));

        Assert.Equal(CardProblem.BootloaderMissing, error.Problem);
        Assert.True(bootloader.AsSpan().SequenceEqual(ReadRange(disk, ImageLayout.BootloaderOffset, bootloader.Length)));
        Assert.Equal(extlinux, ReadFatFile(disk, @"extlinux\extlinux.conf"));
        Assert.Equal(dtb, ReadFatFile(disk, "dtb.img"));
    }

    [Fact]
    public void A_read_back_mismatch_fails()
    {
        using var raw = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true);
        using var disk = new FlipReadAfterFlush(raw, SyntheticCard.ProDtb);
        byte[] bootloader = ReadRange(disk, ImageLayout.BootloaderOffset, ImageLayout.FatPartitionOffset - ImageLayout.BootloaderOffset);

        using var card = CardSession.Open(disk);
        var error = Assert.Throws<CardException>(() => card.CopyDtb(SyntheticCard.ProDtbName));

        Assert.Equal(CardProblem.DeviceTreeMismatch, error.Problem);
        Assert.Contains("does not match", error.Message, StringComparison.Ordinal);
        Assert.Contains(SyntheticCard.ProDtbName, error.Message, StringComparison.Ordinal);
        Assert.True(bootloader.AsSpan().SequenceEqual(ReadRange(disk, ImageLayout.BootloaderOffset, bootloader.Length)));
        Assert.True(disk.FlippedRead, "The read-back never saw different bytes.");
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

    /// <summary>
    /// After the card is flushed, the next read that contains the device tree
    /// returns one flipped byte. That is the read-back the copy compares.
    /// </summary>
    private sealed class FlipReadAfterFlush : Stream
    {
        private readonly Stream _inner;
        private readonly byte[] _needle;
        private bool _armed;
        private bool _flipped;

        public FlipReadAfterFlush(Stream inner, byte[] needle)
        {
            _inner = inner;
            _needle = needle;
        }

        public bool FlippedRead => _flipped;

        public override bool CanRead => _inner.CanRead;

        public override bool CanSeek => _inner.CanSeek;

        public override bool CanWrite => _inner.CanWrite;

        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => _inner.Position = value;
        }

        public override void Flush()
        {
            _inner.Flush();
            _armed = true;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return Read(buffer.AsSpan(offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            int read = _inner.Read(buffer);
            MaybeFlip(buffer[..read]);
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            return _inner.Seek(offset, origin);
        }

        public override void SetLength(long value)
        {
            _inner.SetLength(value);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            _inner.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            _inner.Write(buffer);
        }

        private void MaybeFlip(Span<byte> data)
        {
            if (!_armed || _flipped || data.Length == 0)
            {
                return;
            }

            int at = data.IndexOf(_needle);
            if (at < 0)
            {
                return;
            }

            data[at] ^= 0xFF;
            _flipped = true;
        }
    }
}
