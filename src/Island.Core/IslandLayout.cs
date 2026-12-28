namespace Island.Core;

public enum Part { Art, Bars, Digits, Ring, Phone, Mute, Tree, Load, LoadText }

public readonly record struct Spot(double X, double Y, double Size);

public sealed class IslandLayout
{
    public const double Height = 36, OpenWidth = 490, ClockHeight = 194, Margin = 32, MaxStretch = 67, RowHeight = 44;
    public double W { get; }
    public double H { get; }
    public double Ear { get; }
    public double Radius { get; }
    readonly Dictionary<Part, Spot> spots = new()
    {
        [Part.Art] = new(-50, 18, 25), [Part.Bars] = new(50, 18, 18), [Part.Digits] = new(10, 18, 14.5),
        [Part.Ring] = new(-50, 18, 19), [Part.Phone] = new(-50, 18, 1), [Part.Mute] = new(50, 18, 28),
        [Part.Tree] = new(-50, 18, 24), [Part.Load] = new(-50, 18, 17), [Part.LoadText] = new(50, 18, 1),
    };
    readonly HashSet<Part> shown = [];

    public Spot this[Part part] => spots[part];
    public bool Shows(Part part) => shown.Contains(part);
    void Show(Part part, double x, double y, double size) { spots[part] = new(x, y, size); shown.Add(part); }

    public static double Stretch(double by) => by > 0 ? MaxStretch * (1 - 1 / (by * .6 / MaxStretch + 1)) : 0;

    public static double PageHeight(Page page, IslandState s) => page switch
    {
        Page.Music => !s.HasTrack ? 112 : s.HasLyrics ? 306 : 188,
        Page.Timer => ClockHeight,
        Page.Shelf => 186,
        Page.Search => 104 + RowHeight * Math.Max(1, s.FoundRows),
        _ => 138,
    };

    /// <param name="digits">Width of the clock's digits at 43 px.</param>
    public IslandLayout(IslandState s, double digits, double keyboard = 240)
    {
        var mode = s.Mode;
        double small = digits * 14.5 / 43;
        (W, H, Ear, Radius) = mode switch
        {
            Mode.Thin => (110, 5, 0, 3),
            Mode.Compact => (s.Call != null ? 172 : s.Clock != null || s.CountsYear ? 112 + small : s.ShowsMusic ? 150 : 186, Height, 7, 13),
            Mode.Lyric => (424, 40, 7, 15),
            Mode.Flash => (s.Flash switch { Flash.Level => 278, Flash.Keyboard => keyboard, _ => 294 }, Height, 7, 13),
            Mode.Activity when s.Activity == Activity.Midnight => (318, 92, 11, 32),
            Mode.Activity or Mode.Ringing => (450, 84, 11, 30),
            Mode.Drop => (446, 134, 16, 34),
            Mode.Open => (OpenWidth, PageHeight(s.Open!.Value, s), 16, PageHeight(s.Open!.Value, s) > 145 ? 36 : 32),
            Mode.Winding => (OpenWidth, Math.Max(ClockHeight, s.Pull!.From) + Stretch(s.Pull.By), 16, 36),
            _ => (150.0, Height, 7.0, 13.0),
        };
        if (s.IsPeeking && mode is not (Mode.Open or Mode.Drop or Mode.Winding)) { W += 26; H += 9; Radius += 3; }

        double edge = W / 2 - Ear - 7, y = H / 2, side = W / 2 - Margin;
        if (mode is Mode.Compact or Mode.Lyric)
        {
            if (s.Call != null) { Show(Part.Phone, -edge + 1, y, 1); Show(Part.Mute, edge - 14, y, 28); }
            else
            {
                bool clock = s.Clock != null, counts = clock || s.CountsYear;
                if (s.ShowsMusic) Show(Part.Art, -edge + 12.5, y, 25);
                if (counts) { Show(Part.Digits, edge - 1 - small, y, 14.5); if (!s.ShowsMusic) Show(clock ? Part.Ring : Part.Tree, -edge + 11, y, clock ? 19 : 24); }
                else if (s.ShowsMusic) Show(Part.Bars, edge - 12, y, 18);
                else { Show(Part.Load, -edge + 11, y, 17); Show(Part.LoadText, edge - 2, y, 1); }
            }
        }
        if (mode == Mode.Open && s.HasTrack)
        {
            if (s.Open == Page.Music) { Show(Part.Art, -side + 40, 56, 80); Show(Part.Bars, side - 10, 71, 20); }
            else Show(Part.Art, -side + 14.5, 20, 29);
        }
        if (mode == Mode.Open && s.Open == Page.Timer) Show(Part.Digits, -side, 68, 43);
        if (mode == Mode.Winding)
        {
            double room = H - 121, size = Math.Min(72, room * .62);
            Show(Part.Digits, -digits * size / 43 / 2, 36 + room / 2, size);
        }
    }
}
