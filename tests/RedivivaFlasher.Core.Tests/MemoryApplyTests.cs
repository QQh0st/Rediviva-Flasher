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

    [Fact]
    public void Reading_a_card_does_not_flush_the_disk()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr4, includeDtbImage: true);
        var readOnly = new ReadOnlyView(disk);

        using (var card = CardSession.Open(readOnly))
        {
            _ = card.Inspect();
        }

        Assert.Equal(0, readOnly.FlushCount);
    }

    /// <summary>A disk opened for reading. Flush is counted and must not be called.</summary>
    private sealed class ReadOnlyView : Stream
    {
        private readonly Stream _inner;

        public ReadOnlyView(Stream inner)
        {
            _inner = inner;
        }

        public int FlushCount { get; private set; }

        public override bool CanRead => _inner.CanRead;

        public override bool CanSeek => _inner.CanSeek;

        public override bool CanWrite => false;

        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => _inner.Position = value;
        }

        public override void Flush()
        {
            FlushCount++;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return _inner.Read(buffer, offset, count);
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            return _inner.Seek(offset, origin);
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
