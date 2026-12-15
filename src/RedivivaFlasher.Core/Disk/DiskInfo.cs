// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Globalization;

namespace RedivivaFlasher.Core.Disk;

/// <summary>
/// One physical disk, as the operating system describes it. The Windows
/// and Linux backends fill this in. The safety checks do not care which system did.
/// </summary>
public sealed class DiskInfo
{
    /// <summary>System path, such as \\.\PHYSICALDRIVE2.</summary>
    public required string Id { get; init; }

    /// <summary>Model string shown in the confirmation screen. The user types this.</summary>
    public required string Name { get; init; }

    public required long SizeBytes { get; init; }

    /// <summary>True for USB, removable media, or a USBSTOR device.</summary>
    public required bool IsRemovable { get; init; }

    /// <summary>True when this disk holds the running operating system.</summary>
    public required bool IsSystemDisk { get; init; }

    /// <summary>True for an internal disk. A USB reader that reports "fixed" media is still removable.</summary>
    public required bool IsFixed { get; init; }

    public bool NeedsLargeDiskConfirmation => SizeBytes > RedivivaFlasher.Core.ImageLayout.LargeDiskBytes;

    public string SizeText => FormatBytes(SizeBytes);

    /// <summary>
    /// The choice summary: the size and the drive, such as "61.9 GB, PHYSICALDRIVE4".
    /// The model string is the long reader name and is not used here.
    /// </summary>
    public string ChoiceSummary
    {
        get
        {
            string drive = Id;
            if (drive.StartsWith(@"\\.\", StringComparison.Ordinal))
            {
                drive = drive[4..];
            }
            else if (drive.StartsWith(@".\", StringComparison.Ordinal))
            {
                drive = drive[2..];
            }

            return SizeText + ", " + drive;
        }
    }

    /// <summary>Decimal units, because that is how card capacity is sold.</summary>
    public static string FormatBytes(long bytes)
    {
        if (bytes < 0)
        {
            bytes = 0;
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1000 && unit < units.Length - 1)
        {
            value /= 1000;
            unit++;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{value:0.#} {units[unit]}");
    }
}
