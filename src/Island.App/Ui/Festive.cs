using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Island.App.Ui;

/// <summary>A small tree, drawn on a field of 24 by 24 around its middle.</summary>
sealed class LittleTree : FrameworkElement
{
    static Brush B(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
    static readonly Brush Trunk = B(140, 92, 58), Red = B(255, 82, 70), Gold = B(255, 206, 92), Sky = B(96, 176, 255);
    static readonly Pen[] Greens = [Round(24, 122, 74), Round(36, 148, 88), Round(56, 176, 106)];
    static Pen Round(byte r, byte g, byte b) { var p = new Pen(B(r, g, b), 1.8) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
    static readonly Geometry[] Tiers = [Tier(-2, 7.4, 7.6), Tier(-5.6, 3, 5.8), Tier(-8.6, -1.6, 4)];
    static Geometry Tier(double top, double low, double half) { var g = Geometry.Parse(FormattableString.Invariant($"M0 {top}L{half} {low}Q0 {low + 1.8} {-half} {low}Z")); g.Freeze(); return g; }
    static readonly Geometry Star = Spikes();
    static Geometry Spikes() { var g = new StreamGeometry(); using (var c = g.Open()) for (int i = 0; i < 10; i++) { double a = i * Math.PI / 5 - Math.PI / 2, r = i % 2 == 0 ? 3.1 : 1.3; var p = new Point(Math.Cos(a) * r, -9.4 + Math.Sin(a) * r); if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, true, false); } g.Freeze(); return g; }
    public LittleTree() => IsHitTestVisible = false;
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRoundedRectangle(Trunk, null, new(-1.5, 7.6, 3, 3.8), .8, .8); for (int i = 0; i < 3; i++) dc.DrawGeometry(Greens[i].Brush, Greens[i], Tiers[i]);
        foreach (var (x, y, b) in new[] { (-3.8, 6.1, Red), (2.6, 5.3, Gold), (-.6, 1.2, Sky), (3, .8, Red), (-1.6, -3, Gold) }) dc.DrawEllipse(b, null, new(x, y), 1.25, 1.25);
        dc.DrawGeometry(Gold, null, Star);
    }
}

/// <summary>Lights on a string beneath the island. They follow its size and swing a little afterwards.</summary>
sealed class Garland : FrameworkElement
{
    const int Count = 9, Room = 26; const double Knot = 7;
    static readonly Color[] Colours = [Color.FromRgb(255, 78, 70), Color.FromRgb(255, 196, 74), Color.FromRgb(76, 214, 112), Color.FromRgb(92, 170, 255), Color.FromRgb(255, 126, 200)];
    static readonly ImageSource[] on = new ImageSource[Colours.Length], off = new ImageSource[Colours.Length];
    static readonly Pen wire = new(new SolidColorBrush(Color.FromRgb(30, 78, 52)), 1.4);
    readonly double[] turn = new double[Count], pace = new double[Count], glow = new double[Count];
    readonly Live show; readonly Func<double, bool> step; double w, h, edge, light, was = -1, clock;
    public bool IsShown => show.Target > 0;

    public Garland() { IsHitTestVisible = false; Array.Fill(glow, 1); step = Swing; show = new(0, v => { light = v; Opacity = Math.Clamp(v, 0, 1); Visibility = v < .004 ? Visibility.Hidden : Visibility.Visible; InvalidateVisual(); }, .004); }

    static void Paint()
    {
        if (on[0] != null) return;
        for (int i = 0; i < Colours.Length; i++)
            foreach (bool lit in new[] { true, false })
            {
                var v = new DrawingVisual(); var c = Colours[i]; var dark = Color.FromRgb((byte)(c.R * .5), (byte)(c.G * .5), (byte)(c.B * .5));
                using (var dc = v.RenderOpen())
                {
                    if (lit) dc.DrawEllipse(new RadialGradientBrush([new(Color.FromArgb(200, c.R, c.G, c.B), 0), new(Color.FromArgb(66, c.R, c.G, c.B), .45), new(Color.FromArgb(0, c.R, c.G, c.B), 1)]), null, new(Room / 2, Knot + 6.6), 12, 12);
                    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(38, 92, 62)), null, new(Room / 2 - 1.5, Knot - .8, 3, 3.2), .8, .8);
                    dc.DrawGeometry(new SolidColorBrush(lit ? c : dark), null, Geometry.Parse(FormattableString.Invariant($"M{Room / 2 - 1.5} {Knot + 2.2}C{Room / 2 - 4.4} {Knot + 6} {Room / 2 - 3} {Knot + 10.6} {Room / 2} {Knot + 10.6}C{Room / 2 + 3} {Knot + 10.6} {Room / 2 + 4.4} {Knot + 6} {Room / 2 + 1.5} {Knot + 2.2}Z")));
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(lit ? 215 : 60), 255, 255, 255)), null, new(Room / 2 - 1, Knot + 5.6), .8, 1.6);
                }
                var t = new RenderTargetBitmap(Room * 3, Room * 3, 288, 288, PixelFormats.Pbgra32); t.Render(v); t.Freeze(); (lit ? on : off)[i] = t;
            }
    }

    public void Show(bool to) { if (to) Paint(); show.To(to ? 1 : 0, to ? new(.5, .8) : new(.2, 1), true); }

    /// <summary>The island is this large right now.</summary>
    public void Follow(double width, double height, double inset) { if (w == width && h == height && edge == inset) return; w = width; h = height; edge = inset; if (light > 0) InvalidateVisual(); }

    /// <summary>The island is about to be this wide. What hangs from it stays behind at first.</summary>
    public void Push(double width)
    {
        double by = was < 0 ? 0 : Math.Clamp((width - was) / 170, -1, 1); was = width; if (Math.Abs(by) < .08 || !IsShown || Motion.IsReduced) return;
        for (int i = 0; i < Count; i++) pace[i] += by * (i / (Count - 1.0) * 2 - 1) * 620 + by * 40; Motion.Run(step);
    }

    bool Swing(double d)
    {
        bool more = false;
        for (int i = 0; i < Count; i++) { double pull = 62 + i % 3 * 7; pace[i] += (-pull * turn[i] - 4.2 * pace[i]) * d; turn[i] = Math.Clamp(turn[i] + pace[i] * d, -48, 48); if (Math.Abs(turn[i]) > .5 || Math.Abs(pace[i]) > 4) more = true; else turn[i] = pace[i] = 0; }
        InvalidateVisual(); return more;
    }

    /// <summary>Every third light goes out for a moment, one group after the other.</summary>
    public void Twinkle(double d, bool lively)
    {
        clock += d; bool moved = false;
        for (int i = 0; i < Count; i++)
        {
            double p = (clock / 2.8 + i % 3 / 3.0) % 1, want = !lively ? 1 : p < .5 ? 1 : p < .64 ? 1 - (p - .5) / .14 * .9 : p < .84 ? .1 : .1 + (p - .84) / .16 * .9;
            if (Math.Abs(want - glow[i]) > .02 || want == 1 && glow[i] != 1) { glow[i] = want; moved = true; }
        }
        if (moved && light > 0) InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (light <= .004 || w < 60) return; const double rise = 10; double left = (IslandWindow.Wide - w) / 2 + edge, room = w - 2 * edge, top = h - rise - 14 * (1 - Math.Min(1, light)), sag = 2 * (rise + 6.5 + Math.Min(5, w * .012));
        var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new(left, top), false, false); c.QuadraticBezierTo(new(left + room / 2, top + sag), new(left + room, top), true, false); } g.Freeze(); dc.DrawGeometry(null, wire, g);
        for (int i = 0; i < Count; i++)
        {
            double p = .13 + .74 * i / (Count - 1), x = left + room * p, y = top + 2 * sag * p * (1 - p); int n = i % Colours.Length; var at = new Rect(x - Room / 2, y - Knot, Room, Room);
            if (turn[i] != 0) dc.PushTransform(new RotateTransform(turn[i], x, y)); if (glow[i] < 1) dc.DrawImage(off[n], at); if (glow[i] < 1) dc.PushOpacity(glow[i]); dc.DrawImage(on[n], at); if (glow[i] < 1) dc.Pop(); if (turn[i] != 0) dc.Pop();
        }
    }
}

/// <summary>Snow behind the words of the open island.</summary>
sealed class Snow : FrameworkElement
{
    readonly (double X, double Near, double Start, double Sway)[] flakes; readonly Theme theme; readonly Live show; double clock, w, h;
    public Snow(Theme theme)
    {
        this.theme = theme; IsHitTestVisible = false; var r = new Random(2027); flakes = [.. Enumerable.Range(0, 24).Select(_ => (r.NextDouble(), r.NextDouble(), r.NextDouble(), r.NextDouble() * 6.3))];
        show = new(0, v => { Opacity = Math.Clamp(v, 0, 1); Visibility = v < .004 ? Visibility.Hidden : Visibility.Visible; }, .004);
    }
    public void Show(bool on) => show.To(on ? 1 : 0, on ? new(.5, 1) : new(.2, 1), true);
    public bool IsShown => show.Target > 0;
    public void Fall(double d, double width, double height) { clock += d; w = width; h = height; InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        if (w < 60) return; double left = (IslandWindow.Wide - w) / 2;
        foreach (var (x, near, start, sway) in flakes)
        {
            double p = (clock / (10 - near * 4.4) + start) % 1, r = 1 + near * 1.5; dc.PushOpacity((.16 + near * .3) * Math.Min(1, Math.Min(p, 1 - p) * 8));
            dc.DrawEllipse(theme.Text, null, new(left + x * w + Math.Sin(clock * .7 + sway) * 7, p * (h + 8) - 4), r, r); dc.Pop();
        }
    }
}

/// <summary>One line of words that travels when there is no room for all of it.</summary>
sealed class Marquee : Canvas
{
    readonly TextBlock one, two; readonly TranslateTransform way = new(); readonly StackPanel row; readonly double room; string text = ""; bool runs;
    public Marquee(double size, Brush brush, double room, double height)
    {
        this.room = room; Width = room; Height = height; ClipToBounds = true; IsHitTestVisible = false; one = Look.Text("", size, brush, FontWeights.SemiBold); two = Look.Text("", size, brush, FontWeights.SemiBold); one.TextTrimming = two.TextTrimming = TextTrimming.None; two.Margin = new(44, 0, 0, 0);
        row = Look.Row(one, two); row.RenderTransform = way; Children.Add(row);
    }
    public string Text { get => text; set { if (text == value) return; text = value; one.Text = two.Text = value; Go(); } }
    public bool IsSeen { set { if (runs == value) return; runs = value; Go(); } }
    void Go()
    {
        way.BeginAnimation(TranslateTransform.XProperty, null); way.X = 0; one.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); double all = one.DesiredSize.Width; bool fits = all <= room;
        two.Show(!fits); OpacityMask = fits ? null : new LinearGradientBrush([new(Colors.Transparent, 0), new(Colors.Black, .03), new(Colors.Black, .93), new(Colors.Transparent, 1)], 0); if (fits || !runs || Motion.IsReduced) return;
        double far = all + 44, takes = far / 34; var a = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(takes + 2.6) };
        a.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(default))); a.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.6)))); a.KeyFrames.Add(new LinearDoubleKeyFrame(-far, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(takes + 2.6))));
        Timeline.SetDesiredFrameRate(a, 60); way.BeginAnimation(TranslateTransform.XProperty, a);
    }
}

/// <summary>Turns while something is on its way and nobody knows how much is left.</summary>
sealed class Spinner : FrameworkElement
{
    readonly Theme theme; readonly double r; readonly RotateTransform turn = new();
    public Spinner(Theme theme, double r) { this.theme = theme; this.r = r; IsHitTestVisible = false; RenderTransform = turn; }
    public bool Runs { set { if (value == (turn.HasAnimatedProperties)) return; if (!value || Motion.IsReduced) { turn.BeginAnimation(RotateTransform.AngleProperty, null); return; } var a = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.1)) { RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(a, 30); turn.BeginAnimation(RotateTransform.AngleProperty, a); } }
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawEllipse(null, new Pen(theme.Track, r * .42), new(0, 0), r, r); var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new(0, -r), false, false); c.ArcTo(new(r, 0), new(r, r), 0, false, SweepDirection.Clockwise, true, false); }
        g.Freeze(); dc.DrawGeometry(null, new Pen(Theme.Blue, r * .42) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g);
    }
}
