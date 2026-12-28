namespace Island.Core;

public sealed class Countdown
{
    public bool IsUp { get; }
    public bool IsPaused { get; set; }
    public double Total { get; private set; }
    public double Seconds { get; private set; }

    Countdown(bool up, double seconds) { IsUp = up; Total = Seconds = seconds; }
    public static Countdown Minutes(int minutes) => new(false, minutes * 60);
    public static Countdown Stopwatch() => new(true, 0);

    public KeptClock Keep(DateTime now) => new(IsUp, IsPaused, Total, Seconds, now);

    /// <summary>The clock as it would be by now had Islet never been closed. A timer that ran out long ago is gone.</summary>
    public static Countdown? Resume(KeptClock? kept, DateTime now)
    {
        if (kept == null || !double.IsFinite(kept.Seconds) || !double.IsFinite(kept.Total) || kept.Seconds < 0 || kept.Total < 0) return null;
        double away = Math.Max(0, (now - kept.At).TotalSeconds), left = kept.SecondsAt(now); if (!kept.IsUp && !kept.IsPaused && left < -600 || !kept.IsPaused && away > 86400) return null;
        return new(kept.IsUp, Math.Max(0, left)) { Total = kept.Total, IsPaused = kept.IsPaused };
    }

    public bool Advance(double seconds)
    {
        if (IsPaused) return false;
        Seconds = IsUp ? Seconds + seconds : Math.Max(0, Seconds - seconds);
        return !IsUp && Seconds <= 0;
    }

    public void AddMinute() { Seconds += 60; Total = Math.Max(Total + 60, Seconds); }
    public double Left => IsUp || Total <= 0 ? 0 : Seconds / Total;
}

/// <summary>A clock as it's written down, for the next start.</summary>
public sealed record KeptClock(bool IsUp, bool IsPaused, double Total, double Seconds, DateTime At)
{
    internal double SecondsAt(DateTime now) => IsPaused ? Seconds : Seconds + (IsUp ? 1 : -1) * Math.Max(0, (now - At).TotalSeconds);
    public bool IsAsGoodAs(KeptClock? other, DateTime now) => other != null && other.IsUp == IsUp && other.IsPaused == IsPaused && other.Total == Total && Math.Abs(other.SecondsAt(now) - SecondsAt(now)) < 2;
}

public static class TimerStops
{
    public static readonly int[] Minutes = [.. Enumerable.Range(1, 15), .. Enumerable.Range(4, 9).Select(i => i * 5), .. Enumerable.Range(5, 8).Select(i => i * 15)];
    public static int Last => Minutes.Length;

    public static int? At(double pulled, int? current)
    {
        int? Exact(double p) => p < 24 ? null : p < 52 ? 0 : Math.Min(1 + (int)((p - 52) / 10), Last);
        var next = Exact(pulled);
        return next == current || Exact(pulled + ((next ?? -1) > (current ?? -1) ? -2.5 : 2.5)) == current ? current : next;
    }

    public static string Label(int stop)
    {
        if (stop == 0) return "Stopwatch";
        int m = Minutes[stop - 1], h = m / 60, r = m % 60;
        return h == 0 ? $"{m} min" : r == 0 ? $"{h} h" : $"{h} h {r} min";
    }

    public static double Position(double minutes)
    {
        int i = Array.FindIndex(Minutes, m => m >= minutes);
        if (i < 0) return Last;
        double before = i > 0 ? Minutes[i - 1] : 0;
        return i + (minutes - before) / (Minutes[i] - before);
    }
}

public static class TimeText
{
    public static string Of(double seconds, bool tenths = false)
    {
        seconds = Math.Max(0, seconds);
        int whole = (int)seconds, h = whole / 3600, m = whole / 60 % 60, s = whole % 60;
        string tail = $"{s:00}" + (tenths ? $".{(int)(seconds * 10) % 10}" : "");
        return h > 0 ? $"{h}:{m:00}:{tail}" : $"{m}:{tail}";
    }
}
