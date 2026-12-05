// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// The two memory types these handhelds shipped with. DDR3 and DDR4 need
/// different bootloaders, and only DDR3 has the overlay line. The published
/// image is a DDR4 build. This value picks which bootloader and overlay line
/// are written after that image. It does not pick a second image file.
/// </summary>
public enum MemoryKind
{
    Ddr3,
    Ddr4
}
