// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class GzipImageTests
{
    [Fact]
    public void Write_decompresses_and_the_read_back_matches()
    {
        byte[] image = Enumerable.Range(0, 200_000).Select(index => (byte)(index * 17)).ToArray();
        using var gzip = SyntheticCard.Gzip(image);
        long? declared = GzipImageWriter.TryReadUncompressedSize(gzip);
        Assert.Equal(image.Length, declared);

        using var target = new MemoryStream();
        var written = GzipImageWriter.Write(gzip, target);

        Assert.Equal(image.Length, written.Length);
        Assert.Equal(Hashing.Sha256(image), written.Sha256);

        var check = ImageVerifier.Verify(target, written.Length, written.Sha256);
        Assert.True(check.Matches);
        Assert.Equal(written.Sha256, check.ActualSha256);
    }

    [Fact]
    public void Verify_fails_when_a_byte_changes()
    {
        byte[] image = [1, 2, 3, 4, 5, 6, 7, 8];
        using var gzip = SyntheticCard.Gzip(image);
        using var target = new MemoryStream();
        var written = GzipImageWriter.Write(gzip, target);

        target.Position = 3;
        target.WriteByte(0xFF);

        var check = ImageVerifier.Verify(target, written.Length, written.Sha256);
        Assert.False(check.Matches);
    }

    [Fact]
    public void Verify_fails_when_the_card_is_shorter_than_the_image()
    {
        using var card = new MemoryStream([1, 2, 3]);
        var check = ImageVerifier.Verify(card, 10, "anything");
        Assert.False(check.Matches);
    }
}
