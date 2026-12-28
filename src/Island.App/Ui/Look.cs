using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Island.Core;

namespace Island.App.Ui;

sealed class Theme
{
    static Color C(uint rrggbbaa) => Color.FromArgb((byte)rrggbbaa, (byte)(rrggbbaa >> 24), (byte)(rrggbbaa >> 16), (byte)(rrggbbaa >> 8));
    readonly List<(Action<Color, bool> Set, Color Dark, Color Light)> all = [];
    public readonly SolidColorBrush Text, Dim, Fill0, Pane, Fill, Fill2, Track, Rim2, Inverse, Line, GreenInk, OrangeInk;
    public readonly LinearGradientBrush Rim = new() { StartPoint = new(0, 0), EndPoint = new(1, 0) }, Glow = new() { StartPoint = new(0, 0), EndPoint = new(0, 1) };
    public static readonly Brush Blue = Solid(0x0A84FFFF), Orange = Solid(0xFF9F0AFF), Green = Solid(0x30D158FF), Red = Solid(0xFF3B30FF), Black = Brushes.Black, White = Brushes.White;
    public bool? IsLight { get; private set; }

    static SolidColorBrush Solid(uint c) { var b = new SolidColorBrush(C(c)); b.Freeze(); return b; }
    SolidColorBrush Pair(uint dark, uint light) { var b = new SolidColorBrush(C(dark)); all.Add(((c, a) => Go(b, SolidColorBrush.ColorProperty, c, a), C(dark), C(light))); return b; }
    void Stop(LinearGradientBrush to, double at, uint dark, uint light) { var s = new GradientStop(C(dark), at); to.GradientStops.Add(s); all.Add(((c, a) => Go(s, GradientStop.ColorProperty, c, a), C(dark), C(light))); }
    static void Go(Animatable what, DependencyProperty p, Color to, bool animates) => what.BeginAnimation(p, new ColorAnimation(to, TimeSpan.FromSeconds(animates ? .3 : 0)));

    public Theme()
    {
        Text = Pair(0xFFFFFFFF, 0x0B0D12FF); Dim = Pair(0xFFFFFF94, 0x0B0D1294); Fill0 = Pair(0xFFFFFF12, 0xFFFFFF66); Pane = Pair(0x00000024, 0xFFFFFF2E);
        Fill = Pair(0xFFFFFF24, 0x0B0D1214); Fill2 = Pair(0xFFFFFF38, 0x0B0D1226); Track = Pair(0xFFFFFF40, 0x0B0D122E); Rim2 = Pair(0xFFFFFF24, 0xFFFFFF80);
        Inverse = Pair(0x14161CFF, 0xFFFFFFFF); Line = Pair(0xFFFFFF90, 0x0B0D1280); GreenInk = Pair(0x30D158FF, 0x0C7A30FF); OrangeInk = Pair(0xFF9F0AFF, 0xB35600FF);
        Stop(Rim, 0, 0xFFFFFFA8, 0xFFFFFFFF); Stop(Rim, .32, 0xFFFFFF24, 0xFFFFFF80); Stop(Rim, .68, 0xFFFFFF24, 0xFFFFFF80); Stop(Rim, 1, 0xFFFFFFA8, 0xFFFFFFFF);
        Stop(Glow, .55, 0xFFFFFF00, 0xFFFFFF00); Stop(Glow, 1, 0xFFFFFF17, 0xFFFFFF4C);
    }

    public void Set(bool light) { if (IsLight == light) return; bool animates = IsLight != null; IsLight = light; foreach (var (set, d, l) in all) set(light ? l : d, animates); }
}

static class Look
{
    public static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI"), Display = new("Segoe UI Variable Display, Segoe UI");

    public static TextBlock Text(string text, double size, Brush brush, FontWeight? weight = null, double opacity = 1, bool wraps = false) => new()
    {
        Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Normal, Foreground = brush, Opacity = opacity, FontFamily = Font,
        TextTrimming = wraps ? TextTrimming.None : TextTrimming.CharacterEllipsis, TextWrapping = wraps ? TextWrapping.Wrap : TextWrapping.NoWrap, IsHitTestVisible = false,
    };
    public static TextBlock Tabular(this TextBlock t) { Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular); return t; }
    public static T At<T>(this T e, double left, double top, double? w = null, double? h = null) where T : FrameworkElement
    {
        Canvas.SetLeft(e, left); Canvas.SetTop(e, top); if (w is { } x) e.Width = x; if (h is { } y) e.Height = y; return e;
    }
    public static T Margin<T>(this T e, double l, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new(l, t, r, b); return e; }
    public static T Middle<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Center; return e; }
    public static StackPanel Row(params UIElement[] all) { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var e in all) p.Children.Add(e); return p; }
    public static StackPanel Column(params UIElement[] all) { var p = new StackPanel(); foreach (var e in all) p.Children.Add(e); return p; }
    public static Canvas Page(double w, double h, params UIElement[] all) { var c = new Canvas { Width = w, Height = h }; foreach (var e in all) c.Children.Add(e); return c; }
    public static void Show(this UIElement e, bool on) => e.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
}

sealed class Glyph : FrameworkElement
{
    static Geometry P(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }
    static Geometry E(double x, double y, double rx, double ry) { var g = new EllipseGeometry(new Point(x, y), rx, ry); g.Freeze(); return g; }
    static Geometry R(double x, double y, double w, double h, double r) { var g = new RectangleGeometry(new Rect(x, y, w, h), r, r); g.Freeze(); return g; }
    const string Cloud = "M7 18.500a4.500 4.500 0 0 1-.7-8.950 6 6 0 0 1 11.500-.9 5 5 0 0 1-.8 9.850z", High = "M7 14.500a4 4 0 0 1-.7-7.950 6 6 0 0 1 11.300-.9 4.500 4.500 0 0 1-.6 8.850z";
    const string Skip = "M2.5 6.7v10.6a.9 .9 0 0 0 1.4 .75L11.5 13v4.3a.9 .9 0 0 0 1.4 .75l8-5.3a.9 .9 0 0 0 0-1.5l-8-5.3a.9 .9 0 0 0-1.4 .75V11L3.900 5.950a.9 .9 0 0 0-1.4 .75z";
    static readonly Dictionary<string, (Geometry Shape, double Stroke)[]> all = new()
    {
        ["play"] = [(P("M7 5.4v13.2a1.2 1.2 0 0 0 1.850 1l10.3-6.6a1.2 1.2 0 0 0 0-2L8.850 4.4A1.2 1.2 0 0 0 7 5.4z"), 0)],
        ["pause"] = [(R(5.8, 4.5, 4.4, 15, 1.5), 0), (R(13.8, 4.5, 4.4, 15, 1.5), 0)],
        ["next"] = [(P(Skip), 0)],
        ["prev"] = [(Mirror(P(Skip)), 0)],
        ["note"] = [(E(7, 17.5, 3.2, 2.7), 0), (E(16.8, 15.5, 3.2, 2.7), 0), (P("M8.2 17.5V6.3L20 3.7v11.8h-2V8.7l-7.8 1.7v7.1z"), 0)],
        ["timer"] = [(E(12, 13.5, 7.5, 7.5), 2), (P("M12 13.5V9.5M9.5 2.8h5"), 2)],
        ["tray"] = [(P("M4 13l2.5-7.5h11L20 13v4.5a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2zM4 13h4.5l1.2 2.5h4.6l1.2-2.5H20"), 2)],
        ["phone"] = [(P("M6.7 3.5c.6-.3 1.3 0 1.6 .6l1.5 3.3c.2 .5 .1 1-.3 1.4L8 10.3a12 12 0 0 0 5.7 5.7l1.5-1.5c.4-.4 .9-.5 1.4-.3l3.3 1.5c.6 .3 .9 1 .6 1.6l-.8 2.2c-.2 .6-.8 1-1.4 1C10.2 20.5 3.5 13.8 3.5 5.7c0-.6 .4-1.2 1-1.4z"), 0)],
        ["mic"] = [(R(8.8, 2.5, 6.4, 11.5, 3.2), 0), (P("M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5v3.5"), 2)],
        ["micoff"] = [(R(8.8, 2.5, 6.4, 11.5, 3.2), 0), (P("M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5v3.5M4 3.5l16 17"), 2)],
        ["vol"] = [(P("M3.5 9.5v5H7l4.6 3.9a.6 .6 0 0 0 1-.5V6.1a.6 .6 0 0 0-1-.5L7 9.5z"), 0), (P("M16 9a4.3 4.3 0 0 1 0 6M18.5 6.3a8 8 0 0 1 0 11.4"), 2)],
        ["voloff"] = [(P("M3.5 9.5v5H7l4.6 3.9a.6 .6 0 0 0 1-.5V6.1a.6 .6 0 0 0-1-.5L7 9.5z"), 0), (P("M16 9.5l5 5M21 9.5l-5 5"), 2)],
        ["bolt"] = [(P("M13.2 2.5L5 13.6h5.6L9.8 21.5 18.5 10h-5.9z"), 0)],
        ["heart"] = [(P("M12 20.300C5.600 15.700 2.800 12.500 2.800 8.900A4.900 4.900 0 0 1 12 6.700a4.900 4.900 0 0 1 9.200 2.200c0 3.600-2.800 6.800-9.200 11.400z"), 0)],
        ["heart-off"] = [(P("M12 19.300C6.400 15.200 3.800 12.200 3.800 9A4 4 0 0 1 12 7.700 4 4 0 0 1 20.200 9c0 3.200-2.600 6.200-8.200 10.300z"), 1.9)],
        ["vibe"] = [(E(12, 12, 2.3, 2.3), 0), (P("M8.300 8.300a5.200 5.200 0 0 0 0 7.400M15.700 8.300a5.200 5.200 0 0 1 0 7.400M5.300 5.300a9.500 9.500 0 0 0 0 13.400M18.700 5.300a9.500 9.500 0 0 1 0 13.400"), 2)],
        ["search"] = [(E(10.5, 10.5, 6.3, 6.3), 2), (P("M15.3 15.3L20 20"), 2)],
        ["sun"] = [(E(12, 12, 4.4, 4.4), 0), (P("M12 2.8v2M12 19.2v2M2.8 12h2M19.2 12h2M5.500 5.500l1.4 1.4M17.100 17.100l1.4 1.4M5.500 18.500l1.4-1.4M17.100 6.900l1.4-1.4"), 2)],
        ["moon"] = [(P("M19.6 14.6A8.2 8.2 0 0 1 9.4 4.4a8.200 8.200 0 1 0 10.2 10.2z"), 0)],
        ["cloud"] = [(P(Cloud), 0)],
        ["partly"] = [(E(8.2, 8, 3.3, 3.3), 0), (P("M8.2 1.900v1M2.100 8h1M3.900 3.700l.7 .7M12.500 3.700l-.7 .7"), 1.8), (P("M9.6 20.500a3.700 3.700 0 0 1-.5-7.400 5 5 0 0 1 9.500-.6 4 4 0 0 1-.4 8z"), 0)],
        ["fog"] = [(P("M4 8h12M7 12h13M4 16h11M18.500 16h1.500M18.500 8h1"), 2)],
        ["rain"] = [(P(High), 0), (P("M8 17l-1 3M12.500 17l-1 3M17 17l-1 3"), 2)],
        ["snow"] = [(P(High), 0), (P("M7.500 17.500v.01M12 17.500v.01M16.500 17.500v.01M9.700 20.800v.01M14.300 20.800v.01"), 2.4)],
        ["storm"] = [(P(High), 0), (P("M13 14.800l-3 3.600h3.600l-2 3"), 1.9)],
        ["globe"] = [(E(12, 12, 8.500, 8.500), 2), (E(12, 12, 3.800, 8.500), 2), (P("M3.800 12h16.400"), 2)],
        ["x"] = [(P("M6 6l12 12M18 6L6 18"), 2)],
        ["ok"] = [(P("M5 12.5l4.5 4.5L19 7.5"), 2)],
        ["go"] = [(P("M9 5.5h9.5V15M18 6L6 18"), 2)],
        ["ears"] = [(P("M4.5 15v-2.5a7.5 7.5 0 0 1 15 0V15"), 2), (R(3.3, 13.5, 4.4, 7, 2), 0), (R(16.3, 13.5, 4.4, 7, 2), 0)],
        ["quote"] = [(P("M5.5 4.5h13a2.5 2.5 0 0 1 2.5 2.5v7.5a2.5 2.5 0 0 1-2.5 2.5H12l-4.5 3.5V17h-2A2.5 2.5 0 0 1 3 14.5V7a2.5 2.5 0 0 1 2.5-2.5zM7.5 9h9M7.5 12.7h5.5"), 2)],
        ["quote-on"] = [(P("F0 M5.5 3.5h13A3.5 3.5 0 0 1 22 7v7.5a3.5 3.5 0 0 1-3.5 3.5h-6.2l-4.2 3.3a1 1 0 0 1-1.6-.8V18h-1A3.5 3.5 0 0 1 2 14.5V7a3.5 3.5 0 0 1 3.5-3.5zM7 8v2h10V8zm0 3.8v2h6v-2z"), 0)],
        ["gear"] = [(P("M4 7h7M17 7h3M4 17h3M13 17h7"), 2), (E(14, 7, 2.7, 2.7), 2), (E(10, 17, 2.7, 2.7), 2)],
        ["share"] = [(P("M12 14.5V3.5M8 7l4-3.7L16 7M8 10.5H6.5a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2h11a2 2 0 0 0 2-2v-6a2 2 0 0 0-2-2H16"), 2)],
        ["bell"] = [(P("M12 2.5a1.5 1.5 0 0 1 1.5 1.6 6 6 0 0 1 4.5 5.8v4.3l1.7 2.6a.9 .9 0 0 1-.8 1.4H5.1a.9 .9 0 0 1-.8-1.4L6 14.2V9.9a6 6 0 0 1 4.5-5.8A1.5 1.5 0 0 1 12 2.5zM9.5 19.5h5a2.5 2.5 0 0 1-5 0z"), 0)],
        ["cog"] = [(E(12, 12, 6.3, 6.3), 3.4), (P("M12 3.4v2M12 18.6v2M3.4 12h2M18.6 12h2M5.920 5.920l1.4 1.4M16.680 16.680l1.4 1.4M5.920 18.080l1.4-1.4M16.680 7.320l1.4-1.4"), 3.3)],
        ["island"] = [(R(3, 4.5, 18, 15, 3), 2), (P("M7 4.5h10v3.7a2.8 2.8 0 0 1-2.8 2.8H9.8A2.8 2.8 0 0 1 7 8.2z"), 0)],
        ["wave"] = [(P("M4 10v4M8 6.5v11M12 3.5v17M16 7.5v9M20 10v4"), 2)],
        ["caps"] = [(P("M12 3.2l8 8.3h-4.3v4H8.3v-4H4z"), 0), (R(8.3, 17.5, 7.4, 3, 1), 0)],
    };
    static Geometry Mirror(Geometry g) { var c = g.Clone(); c.Transform = new MatrixTransform(-1, 0, 0, 1, 24, 0); c.Freeze(); return c; }

    string icon; Brush brush;
    public Glyph(string icon, double size, Brush brush) { this.icon = icon; this.brush = brush; Width = Height = size; IsHitTestVisible = false; }
    public string Icon { get => icon; set { if (icon == value) return; icon = value; InvalidateVisual(); } }
    public Brush Brush { get => brush; set { if (brush == value) return; brush = value; InvalidateVisual(); } }

    protected override void OnRender(DrawingContext dc) => Draw(dc, icon, brush, new(0, 0, Width, Height));
    public static void Draw(DrawingContext dc, string icon, Brush brush, Rect at)
    {
        dc.PushTransform(new TranslateTransform(at.X, at.Y)); dc.PushTransform(new ScaleTransform(at.Width / 24, at.Height / 24));
        foreach (var (shape, stroke) in all[icon])
            if (stroke == 0) dc.DrawGeometry(brush, null, shape);
            else dc.DrawGeometry(null, new Pen(brush, stroke) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, shape);
        dc.Pop(); dc.Pop();
    }
}

class Tap : Button
{
    static readonly Style Ring = MakeRing();
    readonly Border over;
    readonly ScaleTransform size = new(1, 1);
    readonly Live hover, press;
    public bool IsQuiet { set => Content.Opacity = value ? .76 : 1; }
    public new FrameworkElement Content { get; }

    static Style MakeRing()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BorderBrushProperty, Theme.Blue); border.SetValue(Border.BorderThicknessProperty, new Thickness(2)); border.SetValue(Border.CornerRadiusProperty, new CornerRadius(12)); border.SetValue(FrameworkElement.MarginProperty, new Thickness(-2));
        return new Style { Setters = { new Setter(Control.TemplateProperty, new ControlTemplate { VisualTree = border }) } };
    }

    public Tap(FrameworkElement content, double width, double height, double radius, Brush? rest, Brush over, string name, Action click, bool keyboard = false)
    {
        Content = content; content.HorizontalAlignment = HorizontalAlignment.Center; content.VerticalAlignment = VerticalAlignment.Center; content.IsHitTestVisible = false;
        this.over = new() { Background = over, CornerRadius = new(radius), Opacity = 0, IsHitTestVisible = false };
        var host = new Grid { Children = { new Border { Background = rest ?? Brushes.Transparent, CornerRadius = new(radius) }, this.over, content } };
        Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }; base.Content = host;
        if (!double.IsNaN(width)) Width = width;
        Height = height; Focusable = keyboard; FocusVisualStyle = Ring; Cursor = System.Windows.Input.Cursors.Arrow;
        RenderTransformOrigin = new(.5, .5); RenderTransform = size;
        hover = new(0, v => this.over.Opacity = v); press = new(1, v => size.ScaleX = size.ScaleY = v);
        AutomationProperties.SetName(this, name); Click += (_, e) => { e.Handled = true; click(); };
    }

    bool isChosen;
    /// <summary>Looks as if pointed at, for the arrow keys.</summary>
    public bool IsChosen { get => isChosen; set { if (value == isChosen) return; isChosen = value; hover.To(value || IsMouseOver ? 1 : 0, Move.Still, true); } }
    public double Deep { get; set; } = .94;
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (hover == null) return;
        if (e.Property == IsMouseOverProperty) hover.To(IsMouseOver || isChosen ? 1 : 0, Move.Still, true);
        if (e.Property == IsPressedProperty) press.To(IsPressed ? Deep : 1, IsPressed ? Move.Still : Move.Press);
    }

    public static Tap Pill(Theme t, string? icon, string text, Action click, double height = 28, double pad = 12, double size = 12.5, bool keyboard = false)
    {
        var label = Look.Text(text, size, t.Text, FontWeights.SemiBold); label.Middle();
        var row = Look.Row(); if (icon != null) row.Children.Add(new Glyph(icon, 14, t.Text).Margin(0, 0, 6)); row.Children.Add(label); row.Margin = new(pad, 0, pad, 1);
        return new(row, double.NaN, height, height / 2, t.Fill, t.Fill2, text, click, keyboard);
    }
    public static Tap Round(Theme t, string icon, string name, Action click, bool orange = false, double size = 43) =>
        new(new Glyph(icon, 21, orange ? Theme.Black : t.Text), size, size, size / 2, orange ? Theme.Orange : t.Fill, t.Fill2, name, click);
}

sealed class Switch : ToggleButton
{
    readonly Theme theme;
    readonly Live knob;
    double at;
    public Switch(Theme theme, bool on, string name, Action<bool> changed)
    {
        this.theme = theme; Width = 42; Height = 25; Focusable = true; IsChecked = on; Template = new ControlTemplate(typeof(ToggleButton)); Cursor = System.Windows.Input.Cursors.Arrow;
        knob = new(on ? 1 : 0, v => { at = v; InvalidateVisual(); });
        AutomationProperties.SetName(this, name);
        Click += (_, _) => { Sync(); changed(IsChecked == true); };
    }
    public void Sync(bool? on = null) { if (on is { } v) IsChecked = v; knob.To(IsChecked == true ? 1 : 0, Move.Flash); }
    protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
    protected override void OnRender(DrawingContext dc)
    {
        double t = Math.Clamp(at, 0, 1);
        dc.DrawRoundedRectangle(theme.Fill2, new Pen(theme.Fill, 1), new(0, 0, 42, 25), 12.5, 12.5);
        dc.PushOpacity(t); dc.DrawRoundedRectangle(Theme.Blue, null, new(0, 0, 42, 25), 12.5, 12.5); dc.Pop();
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), null, new(12.5 + 17 * at, 13.5), 10.4, 10.4);
        dc.DrawEllipse(Theme.White, null, new(12.5 + 17 * at, 12.5), 10, 10);
        if (IsKeyboardFocused && System.Windows.Input.InputManager.Current.MostRecentInputDevice is System.Windows.Input.KeyboardDevice) dc.DrawRoundedRectangle(null, new Pen(Theme.Blue, 2), new(-3, -3, 48, 31), 15.5, 15.5);
    }
    protected override void OnIsKeyboardFocusedChanged(DependencyPropertyChangedEventArgs e) { base.OnIsKeyboardFocusedChanged(e); InvalidateVisual(); }
}
