// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher.Core;

/// <summary>
/// Puts the step name in front of an error so the window never shows a bare
/// "Not found" with no idea which step failed.
/// </summary>
public static class StepFailure
{
    public static string Format(string step, Exception ex)
    {
        string detail = string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message.Trim();
        return step + ". " + detail;
    }
}
