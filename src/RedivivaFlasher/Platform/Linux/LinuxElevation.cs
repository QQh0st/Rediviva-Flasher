// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Platform.Linux;

/// <summary>
/// How the window reaches root. The window stays the signed-in user. pkexec
/// starts this same program again as <c>--disk-helper</c>, and that process
/// exits when the disk session ends. There is no root GUI.
/// </summary>
internal static class LinuxElevation
{
    internal static bool IsRoot => LinuxNative.CurrentUserId() == 0;

    /// <summary>
    /// True when a write can be attempted. Root can open the disk itself.
    /// A normal user needs pkexec on PATH. The password is asked later, when
    /// a disk is actually opened. A missing pkexec keeps the write buttons off.
    /// </summary>
    internal static bool CanWrite()
    {
        if (IsRoot)
        {
            return true;
        }

        return Find("pkexec") is not null;
    }

    /// <summary>
    /// Arguments after pkexec. An AppImage is a user-owned FUSE mount, and
    /// root often cannot run the binary inside it, so the helper runs the
    /// AppImage file and lets it extract.
    /// </summary>
    internal static IReadOnlyList<string> HelperArguments(string executable, string? appImage, string socketPath)
    {
        if (!string.IsNullOrEmpty(appImage))
        {
            return [appImage, "--appimage-extract-and-run", "--disk-helper", socketPath];
        }

        return [executable, "--disk-helper", socketPath];
    }

    /// <summary>
    /// The user id the helper will accept on its socket. pkexec sets
    /// PKEXEC_UID to the person who started it. Without that variable the
    /// peer has to be this process, which is what a root shell looks like.
    /// </summary>
    internal static uint ExpectedPeer(string? pkexecUid, uint currentUid)
    {
        if (pkexecUid is not null && uint.TryParse(pkexecUid, out uint parsed))
        {
            return parsed;
        }

        return currentUid;
    }

    /// <summary>
    /// Text for a pkexec that exited before the helper connected. 126 is the
    /// documented "the user dismissed the dialog" status. 127 is "not
    /// authorized" or "the program could not be started". The stderr line
    /// wins when it names the reason.
    /// </summary>
    internal static string ExplainFailure(int exitCode, string stderr)
    {
        string text = stderr.Trim();
        if (Contains(text, "dismissed") || Contains(text, "cancelled") || Contains(text, "canceled"))
        {
            return "The password prompt was cancelled. Nothing was written.";
        }

        if (Contains(text, "No session for cookie")
            || Contains(text, "authentication agent")
            || Contains(text, "setuid"))
        {
            return "No polkit authentication agent is running, or pkexec is not setuid root, so the password prompt could not be shown. Nothing was written.";
        }

        if (Contains(text, "Not authorized") || Contains(text, "not authorized"))
        {
            return "Authorization was refused. Nothing was written.";
        }

        if (exitCode == 126)
        {
            return "The password prompt was cancelled. Nothing was written.";
        }

        if (Contains(text, "No such file") || Contains(text, "not found"))
        {
            return "pkexec could not start the disk helper. Nothing was written.";
        }

        if (text.Length == 0)
        {
            return "The disk helper did not start (pkexec status " + exitCode + "). Nothing was written.";
        }

        return "The disk helper did not start. Nothing was written. " + text;
    }

    internal static string? Find(string name)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (string dir in path.Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(dir, name);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool Contains(string text, string part)
    {
        return text.Contains(part, StringComparison.OrdinalIgnoreCase);
    }
}
