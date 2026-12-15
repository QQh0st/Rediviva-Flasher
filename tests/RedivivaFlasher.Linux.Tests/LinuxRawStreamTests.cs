// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Platform.Linux;

namespace RedivivaFlasher.Linux.Tests;

/// <summary>
/// The raw stream against a regular file. No root and no card. O_DIRECT may
/// be refused by the filesystem; the fallback still has to keep the tail of
/// a short sector, which is what a 666105-byte bootloader write depends on.
/// </summary>
public class LinuxRawStreamTests
{
    /// <summary>H700 bootloader file size. 666112 is that length rounded up to 512.</summary>
    private const int BootloaderBytes = 666105;

    private const int BootloaderAligned = 666112;

    [Fact]
    public void An_unaligned_bootloader_write_keeps_the_rest_of_the_last_sector()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        string path = TempFile();
        try
        {
            int offset = 8192;
            int length = offset + BootloaderAligned;
            var original = new byte[length];
            Array.Fill(original, (byte)0xA5);
            File.WriteAllBytes(path, original);

            var bootloader = new byte[BootloaderBytes];
            Array.Fill(bootloader, (byte)0x11);

            using (LinuxRawStream stream = LinuxRawStream.Open(path, writable: true, length))
            {
                stream.Position = offset;
                stream.Write(bootloader);
                stream.Flush();
            }

            byte[] read = File.ReadAllBytes(path);
            Assert.Equal(original.AsSpan(0, offset).ToArray(), read.AsSpan(0, offset).ToArray());
            Assert.Equal(bootloader, read.AsSpan(offset, BootloaderBytes).ToArray());
            // The last 7 bytes of the sector were not in the file. The stream
            // reads them, writes the file over the front, and puts those 7 back.
            Assert.Equal((byte)0xA5, read[offset + BootloaderBytes]);
            Assert.Equal((byte)0xA5, read[length - 1]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void An_aligned_write_does_not_disturb_the_bytes_around_it()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        string path = TempFile();
        try
        {
            var original = new byte[64 * 1024];
            Array.Fill(original, (byte)0x5C);
            File.WriteAllBytes(path, original);

            var chunk = new byte[4096];
            Array.Fill(chunk, (byte)0x3C);

            using (LinuxRawStream stream = LinuxRawStream.Open(path, writable: true, original.Length))
            {
                stream.Position = 4096;
                stream.Write(chunk, 0, chunk.Length);
                stream.Position = 0;
                var back = new byte[chunk.Length];
                stream.Position = 4096;
                int got = stream.Read(back, 0, back.Length);
                Assert.Equal(chunk.Length, got);
                Assert.Equal(chunk, back);
                stream.Flush();
            }

            byte[] read = File.ReadAllBytes(path);
            Assert.Equal((byte)0x5C, read[4095]);
            Assert.Equal(chunk, read.AsSpan(4096, 4096).ToArray());
            Assert.Equal((byte)0x5C, read[8192]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_write_past_the_end_is_refused()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        string path = TempFile();
        try
        {
            File.WriteAllBytes(path, new byte[1024]);
            using LinuxRawStream stream = LinuxRawStream.Open(path, writable: true, 1024);
            stream.Position = 1000;
            Assert.Throws<IOException>(() => stream.Write(new byte[100]));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string TempFile()
    {
        return Path.Combine(Path.GetTempPath(), "rediviva-raw-" + Guid.NewGuid().ToString("N"));
    }
}
