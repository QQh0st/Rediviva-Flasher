// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Disk;

/// <summary>
/// The confirmation the window collected. A write is refused without one,
/// and a confirmation for one disk cannot be reused for another.
/// </summary>
public sealed class WriteAuthorization
{
    public required string DiskId { get; init; }

    /// <summary>What the user typed. For a flash it must be the confirm phrase, ignoring case and surrounding space.</summary>
    public required string TypedName { get; init; }

    /// <summary>Flash erases the card and requires the phrase. Repair does not.</summary>
    public bool RequirePhrase { get; init; } = true;

    /// <summary>The extra checkbox for a disk larger than 512 GB.</summary>
    public bool LargeDiskConfirmed { get; init; }
}
