// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// The two memory types these handhelds shipped with. DDR3 and DDR4 need
/// different bootloaders, and only DDR3 has the overlay line.
/// </summary>
public enum MemoryKind
{
    Ddr3,
    Ddr4
}
