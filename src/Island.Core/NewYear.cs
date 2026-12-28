namespace Island.Core;

/// <summary>How far away New Year is. Null outside the season, which runs from 15 December to 7 January.</summary>
public sealed record NewYear(int Year, DateTime Midnight, TimeSpan Left)
{
    public const int FirstDay = 15, LastDay = 7;
    public bool HasBegun => Left <= TimeSpan.Zero;
    public bool IsLastHour => !HasBegun && Left.TotalHours < 1;

    public static NewYear? At(DateTime now)
    {
        if (now.Month == 1 && now.Day <= LastDay) { var start = new DateTime(now.Year, 1, 1); return new(now.Year, start, start - now); }
        if (now.Month != 12 || now.Day < FirstDay) return null;
        var next = new DateTime(now.Year + 1, 1, 1); return new(next.Year, next, next - now);
    }

    public string Words
    {
        get
        {
            if (HasBegun) return $"Happy {Year}"; if (IsLastHour) return $"{Year} is close";
            int days = (int)Left.TotalDays, hours = (int)Left.TotalHours;
            return days > 0 ? $"{Year} in {days} {(days == 1 ? "day" : "days")}" : $"{Year} in {hours} {(hours == 1 ? "hour" : "hours")}";
        }
    }

    /// <summary>Whoever was away at midnight still gets the fireworks for a day and a half.</summary>
    public bool IsWorthCelebrating(int celebrated) => HasBegun && celebrated < Year && -Left.TotalHours <= 36;
}
