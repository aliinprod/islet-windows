using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Island.Core;

namespace Island.App.Ui;

sealed class Bars(Theme theme) : FrameworkElement
{
    static readonly double[][] Waves = [[.35, .8, .45, .68, .3], [.6, .35, 1, .5, .82], [.3, .68, .45, .8, .35], [.82, .5, 1, .35, .6]];
    static readonly double[] Pace = [1.35, 1.6, 1.15, 1.45], Shift = [0, 0, .5, .8];
    readonly double[] tall = [.15, .15, .15, .15];
    public void Beat(double seconds, double dt, bool plays)
    {
        bool moved = false;
        for (int i = 0; i < 4; i++)
        {
            double want = .15;
            if (plays && !Motion.IsReduced)
            {
                double p = (seconds + Shift[i]) / Pace[i] % 2, q = (p > 1 ? 2 - p : p) * 4; int k = Math.Min(3, (int)q); double f = q - k; f = f * f * (3 - 2 * f);
                want = Waves[i][k] + (Waves[i][k + 1] - Waves[i][k]) * f;
            }
            else if (plays) want = Waves[i][2] * .7;
            double now = tall[i] + (want - tall[i]) * Math.Min(1, dt * 14);
            if (Math.Abs(now - tall[i]) > .002) { tall[i] = now; moved = true; }
        }
        if (moved) InvalidateVisual();
    }
    public bool IsLow => tall.All(t => t < .16);
    protected override void OnRender(DrawingContext dc) { for (int i = 0; i < 4; i++) { double h = 20 * tall[i]; dc.DrawRoundedRectangle(theme.Text, null, new(-10 + i * 17 / 3.0, -h / 2, 3, h), 1.5, 1.5); } }
}

/// <summary>Clock digits drawn from the left, centred on the line; a changed digit rolls.</summary>
sealed class Digits : FrameworkElement
{
    static readonly Typeface Big = new(Look.Display, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal), Small = new(Look.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    readonly Theme theme;
    readonly Live roll;
    readonly Dictionary<(char, bool), FormattedText> glyphs = [];
    string text = "", old = "";
    double at = 1; int way = 1; bool isSmall;
    public Digits(Theme theme) { this.theme = theme; roll = new(1, v => { at = v; InvalidateVisual(); }); }
    public bool IsSmall { get => isSmall; set { if (isSmall == value) return; isSmall = value; InvalidateVisual(); } }
    public string Text => text;

    public bool Set(string to, bool down)
    {
        if (to == text) return false;
        bool resized = to.Length != text.Length;
        old = resized || to.Contains('.') || Motion.IsReduced ? to : text; text = to; way = down ? -1 : 1;
        if (old == to) roll.Jump(1); else { roll.Jump(0); roll.To(1, new(.32, 1)); }
        return resized;
    }

    FormattedText Glyph(char c)
    {
        if (glyphs.TryGetValue((c, isSmall), out var g)) return g;
        return glyphs[(c, isSmall)] = new(c.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, isSmall ? Small : Big, 43, theme.Text, null, TextFormattingMode.Ideal, 1);
    }
    double Room(char c) => char.IsDigit(c) ? Glyph('0').WidthIncludingTrailingWhitespace : Glyph(c).WidthIncludingTrailingWhitespace;
    public double Wide(string s) => s.Sum(Room);
    public double Wide() => Wide(text);

    protected override void OnRender(DrawingContext dc)
    {
        double x = 0;
        for (int i = 0; i < text.Length; i++)
        {
            double room = Room(text[i]);
            void One(char c, double y, double o)
            {
                if (o <= .01) return; var g = Glyph(c); if (o < 1) dc.PushOpacity(o);
                dc.DrawText(g, new(x + (room - g.WidthIncludingTrailingWhitespace) / 2, -g.Height / 2 + y)); if (o < 1) dc.Pop();
            }
            if (at < 1 && i < old.Length && old[i] != text[i]) { One(old[i], -way * 21 * at, 1 - at); One(text[i], way * 21 * (1 - at), at); }
            else One(text[i], 0, 1);
            x += room;
        }
    }
}

sealed class Ring(Theme theme) : FrameworkElement
{
    double left = 1;
    public double Left { set { if (Math.Abs(left - value) < .004) return; left = value; InvalidateVisual(); } }
    protected override void OnRender(DrawingContext dc)
    {
        const double r = 7.5; dc.DrawEllipse(null, new Pen(theme.Track, 3.4), new(0, 0), r, r);
        if (left <= 0) return; var pen = new Pen(Theme.Orange, 3.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (left >= .999) { dc.DrawEllipse(null, pen, new(0, 0), r, r); return; }
        double a = left * 2 * Math.PI; var g = new StreamGeometry();
        using (var c = g.Open()) { c.BeginFigure(new(0, -r), false, false); c.ArcTo(new(r * Math.Sin(a), -r * Math.Cos(a)), new(r, r), 0, a > Math.PI, SweepDirection.Clockwise, true, false); }
        g.Freeze(); dc.DrawGeometry(null, pen, g);
    }
}

sealed class Scrubber : FrameworkElement
{
    readonly Theme theme; readonly Live thick;
    double tall = 5.5, value; bool drags;
    public event Action<double>? Moving, Dropped;
    public Scrubber(Theme theme) { this.theme = theme; Height = 24; thick = new(5.5, v => { tall = v; InvalidateVisual(); }, .02); }
    public bool IsDragging => drags;
    public double Value { get => value; set { if (drags || Math.Abs(this.value - value) < .0004) return; this.value = value; InvalidateVisual(); } }
    void Take(MouseEventArgs e) { value = Math.Clamp(e.GetPosition(this).X / Math.Max(1, ActualWidth), 0, 1); InvalidateVisual(); Moving?.Invoke(value); }
    protected override void OnMouseEnter(MouseEventArgs e) => thick.To(10, Move.Press);
    protected override void OnMouseLeave(MouseEventArgs e) { if (!drags) thick.To(5.5, Move.Fade); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { if (!IsEnabled) return; drags = CaptureMouse(); Take(e); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (drags) Take(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!drags) return; e.Handled = true; ReleaseMouseCapture(); }
    protected override void OnLostMouseCapture(MouseEventArgs e) { if (!drags) return; drags = false; Dropped?.Invoke(value); if (!IsMouseOver) thick.To(5.5, Move.Fade); }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, y = (24 - tall) / 2; dc.DrawRectangle(Brushes.Transparent, null, new(0, 0, w, 24));
        dc.PushClip(new RectangleGeometry(new Rect(0, y, w, tall), tall / 2, tall / 2)); dc.DrawRectangle(theme.Track, null, new(0, y, w, tall)); dc.DrawRectangle(theme.Text, null, new(0, y, w * value, tall)); dc.Pop();
    }
}

sealed class LevelBar : FrameworkElement
{
    readonly Theme theme; readonly Live level, strain;
    double at, push;
    public LevelBar(Theme theme) { this.theme = theme; Height = 12; IsHitTestVisible = false; level = new(0, v => { at = v; InvalidateVisual(); }); strain = new(0, v => { push = v; InvalidateVisual(); }, .02); }
    public void Set(double to, bool jumps) { if (jumps) level.Jump(to); else level.To(to, Move.Flash); }
    public void Strain() { strain.To(5, Move.Still); var d = new Delay(); d.Set(110, () => strain.To(0, Move.Press)); }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, x = Math.Clamp(at, 0, 1) * (w - 12) + push;
        dc.DrawRoundedRectangle(theme.Track, null, new(0, 3, w + push, 6), 3, 3); dc.DrawRoundedRectangle(theme.Text, null, new(0, 3, x + 6, 6), 3, 3);
        dc.DrawEllipse(theme.Text, new Pen(new SolidColorBrush(Color.FromArgb(36, 0, 0, 0)), 1.5), new(x + 6, 6), 6, 6);
    }
}

sealed class Languages : FrameworkElement
{
    static readonly Typeface Face = new(Look.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    readonly Theme theme; readonly Live x, w;
    FormattedText[] names = []; double[] lefts = []; double left, wide; int chosen;
    public Languages(Theme theme) { this.theme = theme; Height = 22; IsHitTestVisible = false; x = new(0, v => { left = v; InvalidateVisual(); }, .05); w = new(0, v => { wide = v; InvalidateVisual(); }, .05); }
    public void Set(IReadOnlyList<string> all, int now)
    {
        bool isNew = names.Length != all.Count || !names.Select(n => n.Text).SequenceEqual(all); chosen = now;
        if (isNew)
        {
            names = [.. all.Select(n => new FormattedText(n, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 12.5, theme.Text, 1))];
            lefts = new double[names.Length + 1]; for (int i = 0; i < names.Length; i++) lefts[i + 1] = lefts[i] + names[i].WidthIncludingTrailingWhitespace + 18; Width = lefts[^1];
        }
        for (int i = 0; i < names.Length; i++) names[i].SetForegroundBrush(i == now ? theme.Inverse : theme.Text);
        double to = lefts[now], size = lefts[now + 1] - lefts[now];
        if (isNew) { x.Jump(to); w.Jump(size); } else { x.To(to, Move.Flash); w.To(size, Move.Flash); }
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        if (names.Length == 0) return; dc.DrawRoundedRectangle(theme.Text, null, new(left, 0, wide, 22), 7, 7);
        for (int i = 0; i < names.Length; i++) dc.DrawText(names[i], new(lefts[i] + 9, 11 - names[i].Height / 2));
    }
}

/// <summary>The scale under the timer: point at it to choose, or watch the mark run back.</summary>
sealed class Ruler : FrameworkElement
{
    static readonly Typeface Face = new(Look.Font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    static readonly int[] Long = [0, 5, 10, 15, 30, 60, 120, 180];
    readonly Theme theme; readonly Live mark;
    double at, lit; string label = ""; bool drags;
    public event Action<int?>? Pointed; public event Action<int>? Chosen;
    public bool TakesPointer = true;
    public Ruler(Theme theme) { this.theme = theme; Height = 47; mark = new(0, v => { at = v; InvalidateVisual(); }); }
    public void Set(double position, string text, bool runs)
    {
        if (label != text || lit != position) { label = text; lit = position; InvalidateVisual(); }
        if (runs) mark.Jump(position); else mark.To(position, Move.Soft);
    }
    int StopAt(MouseEventArgs e) => Math.Clamp((int)Math.Round((e.GetPosition(this).X - 6) / (ActualWidth - 12) * TimerStops.Last), 0, TimerStops.Last);
    protected override void OnMouseMove(MouseEventArgs e) { if (TakesPointer) Pointed?.Invoke(StopAt(e)); }
    protected override void OnMouseLeave(MouseEventArgs e) { if (TakesPointer && !drags) Pointed?.Invoke(null); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { if (!TakesPointer) return; drags = CaptureMouse(); Pointed?.Invoke(StopAt(e)); e.Handled = true; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!drags) return; drags = false; int s = StopAt(e); ReleaseMouseCapture(); e.Handled = true; Chosen?.Invoke(s); }
    protected override void OnLostMouseCapture(MouseEventArgs e) => drags = false;
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, room = w - 12; dc.DrawRectangle(Brushes.Transparent, null, new(0, 0, w, 47));
        for (int i = 0; i <= TimerStops.Last; i++)
        {
            bool tall = Long.Contains(i == 0 ? 0 : TimerStops.Minutes[i - 1]), on = i < lit; if (!on) dc.PushOpacity(.75);
            dc.DrawRoundedRectangle(on ? theme.Text : theme.Dim, null, new(6 + room * i / TimerStops.Last - .85, 0, 1.7, tall ? 16 : 10), .85, .85); if (!on) dc.Pop();
        }
        double x = 6 + room * at / TimerStops.Last; dc.DrawRoundedRectangle(Theme.Orange, null, new(x - 1.7, -1, 3.4, 22), 1.7, 1.7);
        if (label.Length == 0) return;
        var t = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 13, theme.Text, 1);
        dc.DrawText(t, new(Math.Clamp(x - t.Width / 2, 0, w - t.Width), 28));
    }
}
