// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// Edits only the DDR3 overlay line in extlinux.conf. The fdt line is left as
/// the image build wrote it. The keyword match ignores letter case, because
/// U-Boot accepts either. The line this writer adds uses the uppercase keyword
/// the image build uses.
/// </summary>
public static class ExtlinuxConf
{
    private const string OverlayPath = "/overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo";

    public static bool HasDdr3Overlay(string text)
    {
        foreach (var line in SplitLines(text))
        {
            if (IsDdr3OverlayLine(line))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns the file text with the DDR3 overlay line present or absent.
    /// A line that is already in the right state is left unchanged apart from
    /// being rewritten in the canonical form when it is added.
    /// </summary>
    public static string SetDdr3Overlay(string text, bool include)
    {
        string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = new List<string>(SplitLines(text));
        lines.RemoveAll(IsDdr3OverlayLine);

        if (include)
        {
            // Two leading spaces, the same indent the image build uses, placed
            // on the line immediately after FDT /dtb.img.
            string canonical = "  " + ImageLayout.Ddr3OverlayLine;
            int fdt = lines.FindIndex(IsFdtLine);
            if (fdt >= 0)
            {
                lines.Insert(fdt + 1, canonical);
            }
            else
            {
                int append = lines.FindIndex(IsAppendLine);
                if (append >= 0)
                {
                    lines.Insert(append + 1, canonical);
                }
                else if (lines.Count > 0 && lines[^1].Length == 0)
                {
                    // The file ended in a newline, so the split has an empty last entry.
                    lines.Insert(lines.Count - 1, canonical);
                }
                else
                {
                    lines.Add(canonical);
                }
            }
        }

        return string.Join(newline, lines);
    }

    /// <summary>The fdt line, not an FDTOVERLAYS line. The keyword is three letters.</summary>
    private static bool IsFdtLine(string line)
    {
        string trimmed = line.TrimStart();
        if (trimmed.Length < 3 || !trimmed.StartsWith("FDT", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return trimmed.Length == 3 || !char.IsLetterOrDigit(trimmed[3]);
    }

    private static bool IsAppendLine(string line)
    {
        return line.TrimStart().StartsWith("APPEND", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDdr3OverlayLine(string line)
    {
        var tokens = line.Trim().Split([' ', '\t'], 2, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length != 2)
        {
            return false;
        }

        if (!tokens[0].Equals("FDTOVERLAYS", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return tokens[1].Trim().Equals(OverlayPath, StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> SplitLines(string text)
    {
        // Keep a trailing empty entry when the file ends with a newline, so joining restores it.
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
    }
}
