namespace Island.Core;

public enum Mode { Thin, Resting, Compact, Lyric, Flash, Activity, Ringing, Winding, Drop, Open }
public enum Page { Music, Timer, Shelf, Call, Search }
public enum Flash { Level, Keyboard, Power, Word, Year }
public enum Activity { Headphones, Caught, Claude, Hello, Midnight }
public enum Zone { None, Share, Shelf }

public sealed class Pull(double from)
{
    public double From { get; } = from;
    public double By { get; set; }
    public int? Stop { get; set; }
}

public sealed class CallInfo(string app, string? path)
{
    public string App { get; } = app;
    public string? Path { get; } = path;
    public double Seconds { get; set; }
    public bool IsMuted { get; set; }
    public bool IsOver { get; set; }
}

public sealed class IslandState
{
    public bool HasTrack, IsPlaying, IsTired, HasLyrics, PinsLyrics, IsPeeking, IsMaximized;
    public bool HasShelf = true, WindsClock = true, Searches, IsLoading;
    /// <summary>The last hour of the year is counted down.</summary>
    public bool CountsYear;
    public int ShelfCount, FoundRows;
    public Page? Open;
    public Flash? Flash;
    public Activity? Activity;
    public Zone? Drop;
    public Pull? Pull;
    public Countdown? Clock;
    public double? Ringing;
    public CallInfo? Call;

    public bool ShowsMusic => HasTrack && !IsTired;
    public bool ShowsTimerTab => WindsClock || Clock != null;

    public Mode Mode =>
        Drop != null ? Mode.Drop : Pull != null ? Mode.Winding : Open != null ? Mode.Open : Flash != null ? Mode.Flash :
        Ringing != null ? Mode.Ringing : Activity != null ? Mode.Activity :
        Call != null || Clock != null || ShowsMusic || CountsYear || IsLoading ? (ShowsMusic && PinsLyrics && HasLyrics && Call == null ? Mode.Lyric : Mode.Compact) :
        IsPeeking ? Mode.Resting : Mode.Thin;

    public Page FirstPage(bool pointsRight) =>
        Call is { IsOver: false } ? Page.Call : Clock != null && (!ShowsMusic || pointsRight) ? Page.Timer :
        HasTrack ? Page.Music : ShelfCount > 0 && HasShelf ? Page.Shelf : Page.Music;
}
