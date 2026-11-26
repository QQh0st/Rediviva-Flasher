// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Globalization;

namespace RedivivaFlasher.Core.Imaging;

/// <summary>
/// Turns byte counts into the flash progress line. Speed is smoothed over a
/// few seconds so one fast or slow chunk does not make the number jump.
/// </summary>
public sealed class WriteMeter
{
    private const double SmoothingSeconds = 3;
    private long _lastBytes;
    private double _lastElapsed = double.NaN;
    private double _bytesPerSecond;

    public string Amount { get; private set; } = "0 MB";

    public string Rate { get; private set; } = "";

    public void Reset()
    {
        _lastBytes = 0;
        _lastElapsed = double.NaN;
        _bytesPerSecond = 0;
        Amount = "0 MB";
        Rate = "";
    }

    /// <param name="elapsedSeconds">Seconds since the write started, from the same clock each call.</param>
    public void Advance(long written, long? total, double elapsedSeconds)
    {
        if (!double.IsNaN(_lastElapsed))
        {
            double dt = elapsedSeconds - _lastElapsed;
            long delta = written - _lastBytes;
            if (dt >= 0.2 && delta >= 0)
            {
                double instant = delta / dt;
                double alpha = 1 - Math.Exp(-dt / SmoothingSeconds);
                _bytesPerSecond = _bytesPerSecond <= 0
                    ? instant
                    : (alpha * instant) + ((1 - alpha) * _bytesPerSecond);
            }
        }

        _lastElapsed = elapsedSeconds;
        _lastBytes = written;
        Amount = FormatAmount(written, total);
        Rate = FormatRate(written, total);
    }

    private string FormatRate(long written, long? total)
    {
        if (_bytesPerSecond <= 0)
        {
            return "";
        }

        double megabytesPerSecond = _bytesPerSecond / 1_000_000d;
        string speed = megabytesPerSecond.ToString("0.0", CultureInfo.InvariantCulture) + " MB/s";
        if (total is not > 0 || written >= total.Value)
        {
            return speed;
        }

        double remaining = (total.Value - written) / _bytesPerSecond;
        return speed + " · " + FormatRemaining(remaining);
    }

    private static string FormatAmount(long written, long? total)
    {
        string mb = (written / 1_000_000d).ToString("0", CultureInfo.InvariantCulture);
        if (total is not > 0)
        {
            return mb + " MB";
        }

        string gb = (total.Value / 1_000_000_000d).ToString("0.0", CultureInfo.InvariantCulture);
        int percent = (int)Math.Round(written * 100d / total.Value, MidpointRounding.AwayFromZero);
        percent = Math.Clamp(percent, 0, 100);
        return mb + " MB of " + gb + " GB (" + percent + "%)";
    }

    private static string FormatRemaining(double seconds)
    {
        if (seconds < 60)
        {
            return ((int)Math.Round(seconds, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture) + " sec left";
        }

        int whole = (int)Math.Round(seconds, MidpointRounding.AwayFromZero);
        int minutes = whole / 60;
        int secs = whole % 60;
        return minutes.ToString(CultureInfo.InvariantCulture) + " min " + secs.ToString(CultureInfo.InvariantCulture) + " sec left";
    }
}
