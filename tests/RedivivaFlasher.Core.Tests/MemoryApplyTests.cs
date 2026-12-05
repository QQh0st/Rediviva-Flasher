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
    public void A_ddr4_image_with_a_ddr3_choice_writes_the_ddr3_bootloader_and_overlay()
    {
        Assert.Equal(MemoryKind.Ddr4, ImageBootloader.PublishedImageKind);

        using var image = SyntheticCard.Create(MemoryKind.Ddr4);
        byte[] raw = image.ToArray();
        using var gzip = SyntheticCard.Gzip(raw);
        string path = Path.Combine(Path.GetTempPath(), "rediviva-ddr4-" + Guid.NewGuid().ToString("N") + ".img.gz");
        try
        {
            File.WriteAllBytes(path, gzip.ToArray());
            Assert.Equal(SyntheticCard.Ddr4Bootloader, ImageBootloader.Read(path));
        }
        finally
        {
            File.Delete(path);
        }

        using var written = new MemoryStream();
        using (var gzipWrite = SyntheticCard.Gzip(raw))
        {
            GzipImageWriter.Write(gzipWrite, written, progress: null);
        }

        byte[] repairCopy = written.ToArray();
        using (var card = CardSession.Open(written))
        {
            var state = card.Inspect();
            Assert.Equal(ImageBootloader.KindName(MemoryKind.Ddr4), state.BootloaderName);
            Assert.False(state.OverlayPresent);
            Assert.Equal(CardMemoryMatch.Opposite, RepairGate.Match(MemoryKind.Ddr3, state.BootloaderName));
            Assert.True(RepairSwitch.MemoryDiffers(MemoryKind.Ddr3, state.BootloaderName));
            Assert.True(RepairGate.CanSwitchMemory(
                diskSelected: true,
                memorySelected: true,
                RepairGate.Match(MemoryKind.Ddr3, state.BootloaderName)));

            card.Apply(MemoryKind.Ddr3, SyntheticCard.ProDtbName);
        }

        Assert.Equal(SyntheticCard.Ddr3Bootloader, BootloaderRegion.ReadTrimmed(written));
        using (var check = CardSession.Open(written))
        {
            Assert.True(check.Inspect().OverlayPresent);
            Assert.Equal("DDR3", check.Inspect().BootloaderName);
        }

        using var repairDisk = new MemoryStream(repairCopy);
        using (var repair = CardSession.Open(repairDisk))
        {
            repair.ApplyMemory(MemoryKind.Ddr3);
        }

        Assert.Equal(BootloaderRegion.ReadTrimmed(written), BootloaderRegion.ReadTrimmed(repairDisk));
        using var repairCheck = CardSession.Open(repairDisk);
        Assert.True(repairCheck.Inspect().OverlayPresent);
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
        Assert.Contains("Reading the LPDDR3/DDR3 bootloader", error.Message, StringComparison.Ordinal);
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
