// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Disk;

/// <summary>
/// Opens a raw disk for writing. The Windows implementation locks and
/// dismounts volumes before <see cref="Stream"/> can be used. Dispose
/// flushes, unlocks, and asks the system to re-read the partition table.
/// </summary>
public interface IDiskWriteSession : IDisposable
{
    Stream Stream { get; }
}

/// <summary>
/// Lists disks and opens one for a raw write. A Linux backend can implement
/// the same interface later. This version ships the Windows one.
/// </summary>
public interface IDiskBackend
{
    /// <summary>False on a build that has no raw-disk implementation. Windows is the one that returns true.</summary>
    bool IsSupported { get; }

    /// <summary>Removable disks that are not the system disk. Fixed disks are absent.</summary>
    IReadOnlyList<DiskInfo> ListDisks();

    /// <summary>
    /// Opens a removable disk for reading. Does not lock volumes and does not
    /// require the typed confirmation, because nothing is written.
    /// </summary>
    IDiskWriteSession OpenForRead(DiskInfo disk);

    /// <summary>
    /// Checks <see cref="DiskSafety"/>, locks and dismounts volumes, then opens the raw device.
    /// Nothing is written if the lock fails.
    /// </summary>
    IDiskWriteSession OpenForWrite(DiskInfo disk, WriteAuthorization authorization);
}
