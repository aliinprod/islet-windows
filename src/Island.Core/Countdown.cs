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

    public bool Advance(double seconds)
    {
        if (IsPaused) return false;
        Seconds = IsUp ? Seconds + seconds : Math.Max(0, Seconds - seconds);
        return !IsUp && Seconds <= 0;
    }

    public void AddMinute() { Seconds += 60; Total = Math.Max(Total + 60, Seconds); }
    public double Left => IsUp || Total <= 0 ? 0 : Seconds / Total;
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
