// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core.Disk;

/// <summary>Why a disk was refused. The window shows <see cref="Reason"/>.</summary>
public readonly record struct DiskDecision(bool Allowed, string? Reason)
{
    public static DiskDecision Allow() => new(true, null);

    public static DiskDecision Refuse(string reason) => new(false, reason);
}

/// <summary>Thrown when a write was attempted without meeting the safety rules.</summary>
public sealed class DiskSafetyException : Exception
{
    public DiskSafetyException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// The rules that guard every write. The window uses them, and the disk
/// backend calls them again so a caller that skips the window still cannot
/// write a refused disk.
/// </summary>
public static class DiskSafety
{
    /// <summary>The line the user types before a flash erase. A repair does not ask for it.</summary>
    public const string ConfirmPhrase = "yeah man, I wanna do it";

    /// <summary>True when the typed line is the confirm phrase, ignoring case and surrounding space.</summary>
    public static bool PhraseMatches(string? typed)
    {
        if (string.IsNullOrWhiteSpace(typed))
        {
            return false;
        }

        return string.Equals(typed.Trim(), ConfirmPhrase, StringComparison.OrdinalIgnoreCase);
    }

    public static DiskDecision CheckList(DiskInfo disk)
    {
        if (disk.SizeBytes <= 0)
        {
            return DiskDecision.Refuse("This disk has no size.");
        }

        if (disk.IsSystemDisk)
        {
            return DiskDecision.Refuse("This disk is the system disk.");
        }

        if (disk.IsFixed || !disk.IsRemovable)
        {
            return DiskDecision.Refuse("This disk is not removable.");
        }

        return DiskDecision.Allow();
    }

    public static DiskDecision CheckWrite(DiskInfo disk, WriteAuthorization authorization)
    {
        var listed = CheckList(disk);
        if (!listed.Allowed)
        {
            return listed;
        }

        if (!string.Equals(authorization.DiskId, disk.Id, StringComparison.Ordinal))
        {
            return DiskDecision.Refuse("The confirmation is for a different disk.");
        }

        if (authorization.RequirePhrase && !PhraseMatches(authorization.TypedName))
        {
            return DiskDecision.Refuse("Type the confirm phrase to erase this disk.");
        }

        if (disk.NeedsLargeDiskConfirmation && !authorization.LargeDiskConfirmed)
        {
            return DiskDecision.Refuse("This disk is larger than 512 GB and was not confirmed.");
        }

        return DiskDecision.Allow();
    }

    /// <summary>Throws when the disk must not be written. Call this before locking volumes.</summary>
    public static void EnsureCanWrite(DiskInfo disk, WriteAuthorization authorization)
    {
        var decision = CheckWrite(disk, authorization);
        if (!decision.Allowed)
        {
            throw new DiskSafetyException(decision.Reason ?? "This disk cannot be written.");
        }
    }
}
