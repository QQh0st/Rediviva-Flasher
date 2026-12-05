// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class BootloaderMatchTests
{
    private const int FileLength = 666105;

    [Fact]
    public void A_sector_padded_read_of_a_666105_byte_bootloader_matches()
    {
        var ddr3 = new byte[FileLength];
        for (int i = 0; i < ddr3.Length - 1; i++)
        {
            ddr3[i] = (byte)(1 + (i % 251));
        }

        // A zero-trim would drop this byte and miss the file.
        ddr3[^1] = 0x00;

        var image = new byte[ImageLayout.FatPartitionOffset];
        ddr3.CopyTo(image, ImageLayout.BootloaderOffset);
        // Padding in the last sector must not become part of the comparison.
        image[ImageLayout.BootloaderOffset + FileLength] = 0xA5;

        var ddr4 = new byte[] { 0x11, 0x22, 0x33, 0x44 };
        using var disk = new SectorOnlyStream(image);

        var match = BootloaderRegion.Identify(disk,
        [
            new BootloaderReference("DDR3", ddr3),
            new BootloaderReference("DDR4", ddr4)
        ]);

        Assert.True(match.Matched);
        Assert.Equal("DDR3", match.Name);
        Assert.Equal(Hashing.Sha256(ddr3), match.Sha256);
        Assert.Equal(
            "Bootloader: LPDDR3/DDR3 (" + match.Sha256 + ")",
            CardReadout.Bootloader(new CardState(match.Name, match.Sha256, match.Matched, false, true, [], [])));
    }

    [Fact]
    public void Inspect_matches_both_bootloader_files_on_the_card()
    {
        using var disk = SyntheticCard.Create(MemoryKind.Ddr3);
        using var card = CardSession.Open(disk);

        var state = card.Inspect([]);

        Assert.True(state.BootloaderMatched);
        Assert.Equal("DDR3", state.BootloaderName);
        Assert.Equal(Hashing.Sha256(SyntheticCard.Ddr3Bootloader), state.BootloaderSha256);
        Assert.Equal("Bootloader: LPDDR3/DDR3 (" + state.BootloaderSha256 + ")", CardReadout.Bootloader(state));
    }

    /// <summary>Rejects a read whose position or length is not a whole 512-byte sector.</summary>
    private sealed class SectorOnlyStream : Stream
    {
        private readonly byte[] _data;
        private long _position;

        public SectorOnlyStream(byte[] data)
        {
            _data = data;
        }

        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => _data.Length;

        public override long Position
        {
            get => _position;
            set => _position = value;
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return Read(buffer.AsSpan(offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            if (_position % 512 != 0 || buffer.Length % 512 != 0)
            {
                throw new IOException("This disk only reads whole sectors.");
            }

            int count = (int)Math.Min(buffer.Length, _data.Length - _position);
            _data.AsSpan((int)_position, count).CopyTo(buffer);
            _position += count;
            return count;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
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
