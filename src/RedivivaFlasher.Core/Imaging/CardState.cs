// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// What a card has at 8 KiB, in extlinux.conf, and in dtb.img.
/// <see cref="MatchedDtbFile"/> is the device_trees file whose bytes equal dtb.img.
/// </summary>
public sealed record CardState(
    string? BootloaderName,
    string BootloaderSha256,
    bool BootloaderMatched,
    bool OverlayPresent,
    bool DtbImageMissing,
    string? MatchedDtbFile);
