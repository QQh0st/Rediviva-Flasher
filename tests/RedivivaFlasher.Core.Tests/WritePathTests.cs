// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class WritePathTests
{
    [Fact]
    public void The_default_chunk_is_a_large_sector_aligned_block()
    {
        Assert.Equal(16 * 1024 * 1024, GzipImageWriter.ChunkBytes);
        Assert.Equal(0, GzipImageWriter.ChunkBytes % 4096);
    }

    [Fact]
    public void Writes_use_full_chunks_until_the_tail()
    {
        const int chunk = 1024 * 1024;
        byte[] image = new byte[(chunk * 2) + (chunk / 2)];
        for (int i = 0; i < image.Length; i++)
        {
            image[i] = (byte)(i * 3);
        }

        using var gzip = SyntheticCard.Gzip(image);
        using var target = new RecordingStream();
        var written = GzipImageWriter.Write(gzip, target, progress: null, chunk);

        Assert.Equal(image, target.ToArray());
        Assert.Equal(Hashing.Sha256(image), written.Sha256);
        Assert.Equal([chunk, chunk, chunk / 2], target.Sizes);
    }

    [Fact]
    public void Progress_line_names_megabytes_gigabytes_and_percent()
    {
        var meter = new WriteMeter();
        meter.Advance(0, 2_000_000_000, 0);
        meter.Advance(16_000_000, 2_000_000_000, 0.4);

        Assert.Equal("16 MB of 2.0 GB (1%)", meter.Amount);
        Assert.Contains("MB/s", meter.Rate, StringComparison.Ordinal);
        Assert.Contains("left", meter.Rate, StringComparison.Ordinal);
    }

    [Fact]
    public void Speed_settles_after_a_spike()
    {
        var meter = new WriteMeter();
        meter.Advance(0, 2_000_000_000, 0);
        // One very fast chunk, then a steady 20 MB/s.
        meter.Advance(80_000_000, 2_000_000_000, 0.2);
        double spiked = ParseSpeed(meter.Rate);
        for (int step = 1; step <= 15; step++)
        {
            long bytes = 80_000_000 + (step * 20_000_000);
            meter.Advance(bytes, 2_000_000_000, 0.2 + step);
        }

        double settled = ParseSpeed(meter.Rate);
        Assert.InRange(settled, 15, 35);
        Assert.True(settled < spiked);
    }

    private static double ParseSpeed(string rate)
    {
        string number = rate.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        return double.Parse(number, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Records the size of each write. The bytes are kept so the hash can be checked.</summary>
    private sealed class RecordingStream : MemoryStream
    {
        public List<int> Sizes { get; } = [];

        public override void Write(byte[] buffer, int offset, int count)
        {
            Sizes.Add(count);
            base.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Sizes.Add(buffer.Length);
            base.Write(buffer);
        }
    }
}
