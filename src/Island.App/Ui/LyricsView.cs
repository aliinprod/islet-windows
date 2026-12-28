using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Island.Core;

namespace Island.App.Ui;

sealed class SungLine : FrameworkElement
{
    static readonly Typeface Face = new(Look.Font, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    public enum When { Past, Now, Next }
    readonly Theme theme; readonly double size;
    readonly (FormattedText Text, double X, double Y)[] words; readonly double[] sung;
    When when = When.Next; double breath;
    /// <summary>How much of a pause is over. The dots light up one after the other.</summary>
    public double Part = 1;
    public double Tall { get; }

    public SungLine(Theme theme, LyricLine line, double size, double width, bool centred)
    {
        this.theme = theme; this.size = size; words = new (FormattedText, double, double)[line.Words.Length]; sung = new double[words.Length];
        double x = 0, y = 0, step = size * 1.28;
        for (int i = 0; i < words.Length; i++)
        {
            var t = new FormattedText(line.Words[i] + " ", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Face, size, theme.Text, 1);
            if (!centred && x > 0 && x + t.Width > width) { x = 0; y += step; }
            words[i] = (t, x, y); x += t.WidthIncludingTrailingWhitespace;
        }
        Tall = Height = y + step; Width = width;
        if (!centred) return;
        double fit = Math.Min(1, width / Math.Max(1, x)), pad = (width - (x - size * .25) * fit) / 2;
        LayoutTransform = Transform.Identity; RenderTransform = Transform.Identity;
        inner = new MatrixTransform(fit, 0, 0, fit, Math.Max(0, pad), step * (1 - fit) / 2);
    }
    readonly Transform? inner;

    public void Set(When to) { if (when == to) return; when = to; InvalidateVisual(); }
    public void Sing((double At, double Length)[] times, double now)
    {
        bool moved = false;
        for (int i = 0; i < sung.Length; i++) { double p = Math.Clamp((now + .05 - times[i].At) / (times[i].Length + .12), 0, 1); if (Math.Abs(p - sung[i]) > .004 || p != sung[i] && p is 0 or 1) { sung[i] = p; moved = true; } }
        if (words.Length == 0) { breath = now; moved = !Motion.IsReduced; }
        if (moved) InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new(0, 0, Width, Height));
        if (inner != null) dc.PushTransform(inner);
        double line = size * 1.28;
        if (words.Length == 0)
            for (int i = 0; i < 3; i++) { double b = .5 + .5 * Math.Sin(breath * 1.75 - i * .7), r = size * .235 * (.9 + .24 * b); dc.PushOpacity((.5 + .5 * b) * (.35 + .65 * Math.Clamp(Part * 3.3 - i, 0, 1))); dc.DrawEllipse(theme.Text, null, new((inner != null ? -size * .1 : 0) + size * .25 + i * size * .86, line / 2), r, r); dc.Pop(); }
        for (int i = 0; i < words.Length; i++)
        {
            var (t, x, y) = words[i]; double p = when == When.Now ? sung[i] : when == When.Past ? 1 : 0; Brush b = p >= 1 ? theme.Text : theme.Dim;
            if (p is > 0 and < 1)
            {
                double c = -.12 + p * 1.24;
                b = new LinearGradientBrush([new(theme.Text.Color, Math.Clamp(c - .12, 0, 1)), new(theme.Dim.Color, Math.Clamp(c + .12, 0, 1))], new Point(0, 0), new Point(1, 0));
            }
            t.SetForegroundBrush(b); dc.DrawText(t, new(x, y + (line - t.Height) / 2 - p));
        }
        if (inner != null) dc.Pop();
    }
}

/// <summary>The lyrics in the open island: the line being sung on top, and the ones that follow.</summary>
sealed class LyricsBoard : Canvas
{
    sealed class Row(SungLine view, double mid)
    {
        public readonly SungLine View = view; public readonly double Mid = mid;
        public readonly Spring Y = new(0, .05), Size = new(1, .002), Light = new(1, .004);
        public readonly TranslateTransform Place = new(); public readonly ScaleTransform Scale = new() { CenterY = view.Tall / 2 };
        public double Wait, ToY, ToSize = 1, ToLight = 1; public bool IsWaiting;
    }
    readonly Theme theme; readonly double width;
    readonly Delay back = new(); readonly Func<double, bool> step;
    Row[] rows = []; LyricSheet? sheet; (double, double)[] times = [];
    int focus = -1; double length, scroll; bool reads;
    public event Action<double>? Chosen;

    public LyricsBoard(Theme theme, double width, double height)
    {
        this.theme = theme; this.width = width - 64; Width = width; Height = height; ClipToBounds = true; Background = Brushes.Transparent; step = Step;
        OpacityMask = new LinearGradientBrush([new(Colors.Transparent, 0), new(Colors.Black, .2), new(Colors.Black, .66), new(Colors.Transparent, .98)], 90);
    }

    public void Load(LyricSheet? to, double songLength)
    {
        sheet = to; length = songLength; focus = -1; reads = false; Children.Clear(); rows = []; if (to == null) return;
        double y = 0; var made = new List<Row>();
        for (int i = 0; i < to.Lines.Count; i++)
        {
            var v = new SungLine(theme, to.Lines[i], 18.5, width, false); var r = new Row(v, y + v.Tall / 2); y += v.Tall + 10; double at = to.Lines[i].At;
            v.RenderTransform = new TransformGroup { Children = { r.Scale, r.Place } }; SetLeft(v, 32); v.MouseLeftButtonUp += (_, _) => Chosen?.Invoke(at); made.Add(r); Children.Add(v);
        }
        rows = [.. made];
    }

    public void Follow(double seconds, bool jumps = false)
    {
        if (sheet == null) return; int i = sheet.IndexAt(seconds);
        if (i != focus) { bool far = Math.Abs(i - focus) > 6; focus = i; times = sheet.Timing(i, length); Arrange(!jumps && !far, true); } else if (jumps) Arrange(false, false);
        rows[focus].View.Part = sheet.PartOf(focus, seconds, length); rows[focus].View.Sing(times, seconds);
    }

    public void Rest() { if (!reads) return; reads = false; back.Clear(); Arrange(true, false); }

    void Arrange(bool moves, bool late)
    {
        if (focus < 0) return; if (!reads) scroll = rows[focus].Mid;
        for (int i = 0; i < rows.Length; i++)
        {
            var r = rows[i]; int d = i - focus; r.View.Set(d < 0 ? SungLine.When.Past : d == 0 ? SungLine.When.Now : SungLine.When.Next);
            r.ToY = 51 + r.Mid - scroll - r.View.Tall / 2; r.ToSize = d == 0 ? 1 : .94; r.ToLight = d == 0 ? 1 : reads ? d < 0 ? .62 : 1 : d < 0 ? .42 : d == 1 ? .95 : .78;
            if (!moves || Motion.IsReduced) { r.Y.Jump(r.ToY); r.Size.Jump(r.ToSize); r.Light.Jump(r.ToLight); r.IsWaiting = false; Apply(r); }
            else { r.IsWaiting = true; r.Wait = late ? Math.Clamp(d + 1, 0, 5) * .032 : 0; }
        }
        if (moves) Motion.Run(step);
    }

    bool Step(double dt)
    {
        bool more = false;
        foreach (var r in rows)
        {
            if (r.IsWaiting && (r.Wait -= dt) <= 0) { r.IsWaiting = false; r.Y.Aim(r.ToY, reads ? Move.Soft : Move.Lyric); r.Size.Aim(r.ToSize, Move.Lyric); r.Light.Aim(r.ToLight, Move.Lyric); }
            bool a = r.Y.Step(dt), b = r.Size.Step(dt), c = r.Light.Step(dt); more |= a | b | c | r.IsWaiting; if (a | b | c || r.Y.IsStill) Apply(r);
        }
        return more;
    }

    static void Apply(Row r)
    {
        bool seen = r.Y.X > -r.View.Tall - 12 && r.Y.X < 130; r.View.Visibility = seen ? Visibility.Visible : Visibility.Hidden; if (!seen) return;
        r.Place.Y = r.Y.X; r.Scale.ScaleX = r.Scale.ScaleY = r.Size.X; r.View.Opacity = r.Light.X;
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        e.Handled = true; if (rows.Length == 0) return;
        reads = true; scroll = Math.Clamp(scroll - e.Delta * .45, rows[0].Mid, rows[^1].Mid); Arrange(true, false); back.Set(2500, Rest);
    }
}

/// <summary>One line of lyrics in the closed island.</summary>
sealed class LyricsTicker : Canvas
{
    readonly Theme theme; LyricSheet? sheet; double length; int focus = -1; SungLine? now; (double, double)[] times = [];
    public LyricsTicker(Theme theme, double width, double height)
    {
        this.theme = theme; Width = width; Height = height; ClipToBounds = true; IsHitTestVisible = false;
        OpacityMask = new LinearGradientBrush([new(Colors.Transparent, 0), new(Colors.Black, .05), new(Colors.Black, .95), new(Colors.Transparent, 1)], 0);
    }
    public void Load(LyricSheet? to, double songLength) { sheet = to; length = songLength; focus = -1; Children.Clear(); now = null; }
    public void Follow(double seconds)
    {
        if (sheet == null) return; int i = sheet.IndexAt(seconds);
        if (i != focus)
        {
            focus = i; times = sheet.Timing(i, length); var old = now;
            now = new SungLine(theme, sheet.Lines[i], 14.5, Width - 24, true); now.Set(SungLine.When.Now); SetLeft(now, 12); SetTop(now, (Height - now.Tall) / 2 - 1); Children.Add(now);
            Slide(now, 13, 0, 0, 1, null); if (old != null) Slide(old, 0, -13, 1, 0, () => Children.Remove(old));
        }
        now!.Part = sheet.PartOf(i, seconds, length); now.Sing(times, seconds);
    }
    static void Slide(SungLine v, double from, double to, double light, double toLight, Action? done)
    {
        var y = new TranslateTransform(); var s = new ScaleTransform(1, 1, v.Width / 2, v.Tall / 2); v.RenderTransform = new TransformGroup { Children = { s, y } };
        var live = new Live(0, p => { y.Y = from + (to - from) * p; v.Opacity = light + (toLight - light) * p; s.ScaleX = s.ScaleY = 1 - .06 * (done == null ? 1 - p : p); if (p == 1) done?.Invoke(); });
        live.To(1, new(.56, 1));
    }
}
