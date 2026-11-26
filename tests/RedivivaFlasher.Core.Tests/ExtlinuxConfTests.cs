// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher.Core.Tests;

public class ExtlinuxConfTests
{
    private const string Ddr4File = """
        LABEL ROCKNIX
          LINUX /KERNEL
          fdt /dtb.img
          APPEND boot=LABEL=ROCKNIX disk=LABEL=STORAGE quiet

        """;

    [Fact]
    public void Adding_the_overlay_puts_it_after_the_fdt_line()
    {
        // A CRLF checkout turns the raw string into CRLF. Compare the line
        // structure with LF so the assertion does not depend on that.
        string updated = ExtlinuxConf.SetDdr3Overlay(Ddr4File, include: true).ReplaceLineEndings("\n");

        Assert.True(ExtlinuxConf.HasDdr3Overlay(updated));
        int fdt = updated.IndexOf("fdt /dtb.img", StringComparison.Ordinal);
        int overlay = updated.IndexOf(ImageLayout.Ddr3OverlayLine, StringComparison.Ordinal);
        int append = updated.IndexOf("APPEND", StringComparison.Ordinal);
        Assert.True(fdt >= 0 && overlay > fdt && append > overlay);
        Assert.Contains("fdt /dtb.img\n  " + ImageLayout.Ddr3OverlayLine + "\n", updated, StringComparison.Ordinal);
    }

    [Fact]
    public void Removing_the_overlay_keeps_the_fdt_line()
    {
        string withOverlay = ExtlinuxConf.SetDdr3Overlay(Ddr4File, include: true);
        string removed = ExtlinuxConf.SetDdr3Overlay(withOverlay, include: false);

        Assert.False(ExtlinuxConf.HasDdr3Overlay(removed));
        Assert.Contains("fdt /dtb.img", removed, StringComparison.Ordinal);
    }

    [Fact]
    public void A_lowercase_keyword_still_counts_as_present()
    {
        string text = "  fdtoverlays /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo\n";
        Assert.True(ExtlinuxConf.HasDdr3Overlay(text));

        string removed = ExtlinuxConf.SetDdr3Overlay(text, include: false);
        Assert.False(ExtlinuxConf.HasDdr3Overlay(removed));
    }

    [Fact]
    public void Other_overlay_lines_are_left_alone()
    {
        string text = """
            LABEL ROCKNIX
              APPEND boot=LABEL=ROCKNIX
              FDTOVERLAYS /overlays/some-other.dtbo

            """;

        string updated = ExtlinuxConf.SetDdr3Overlay(text, include: true);
        Assert.Contains("FDTOVERLAYS /overlays/some-other.dtbo", updated, StringComparison.Ordinal);
        Assert.True(ExtlinuxConf.HasDdr3Overlay(updated));
    }

    [Fact]
    public void Windows_newlines_are_preserved()
    {
        string text = "LABEL ROCKNIX\r\n  APPEND boot=LABEL=ROCKNIX\r\n";
        string updated = ExtlinuxConf.SetDdr3Overlay(text, include: true);
        Assert.Contains("\r\n", updated, StringComparison.Ordinal);
        Assert.DoesNotContain("\n  FDT", updated.Replace("\r\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }
}
