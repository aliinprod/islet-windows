using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Island.App.Services;
using Island.Core;
using Path = System.Windows.Shapes.Path;

namespace Island.App.Ui;

sealed class View
{
    readonly Live fade, size;
    readonly BitmapCache still = new() { EnableClearType = false };
    public readonly FrameworkElement Root;
    public static double Sharpness = 1;
    public bool IsOn { get; private set; }
    public View(FrameworkElement root, double width)
    {
        Root = root; root.IsHitTestVisible = false; var scale = new ScaleTransform(1, 1); root.RenderTransform = scale; root.RenderTransformOrigin = new(.5, 0); Canvas.SetLeft(root, (IslandWindow.Wide - width) / 2); root.Width = width;
        fade = new(0, v =>
        {
            root.Opacity = v <= .004 ? 0 : Math.Min(1, v);
            Rest();
        }, .004);
        size = new(.6, v => { scale.ScaleX = scale.ScaleY = v; Rest(); });
    }
    void Rest() { if (size != null && fade.X == fade.Target && size.X == size.Target && Root.CacheMode != null) Root.CacheMode = null; }
    public void Show(bool on)
    {
        if (on == IsOn) return; IsOn = on; Root.IsHitTestVisible = on;
#if PROBE
        if (!Motion.Without.Contains("cache"))
#endif
        if (!Motion.IsReduced) { still.RenderAtScale = Sharpness; Root.CacheMode = still; }
        fade.To(on ? 1 : 0, on ? new(.38, 1) : new(.24, 1), true); size.To(on ? 1 : .6, on ? Move.Open : Move.Close);
    }
}

/// <summary>A soft shadow cut from one blurred picture, so that moving it costs next to nothing.</summary>
sealed class Shadow : FrameworkElement
{
    const int Out = 34, Corner = 84, Size = 200;
    static BitmapSource? picture;
    static readonly Dictionary<(int, int), ImageSource> parts = [];
    double w, h;
    public Shadow() { IsHitTestVisible = false; RenderOptions.SetEdgeMode(this, EdgeMode.Aliased); }
    static ImageSource Part(int x, int y, int pw, int ph)
    {
        if (picture == null)
        {
            var v = new DrawingVisual { Effect = new BlurEffect { Radius = 26 } }; using (var dc = v.RenderOpen()) dc.DrawRoundedRectangle(Brushes.Black, null, new(Out, Out, Size - 2 * Out, Size - 2 * Out), 38, 38);
            var t = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32); t.Render(v); t.Freeze(); picture = t;
        }
        if (parts.TryGetValue((x, y), out var p)) return p; var c = new CroppedBitmap(picture, new(x, y, pw, ph)); c.Freeze(); return parts[(x, y)] = c;
    }
    public void Set(double width, double height) { if (w == width && h == height) return; w = width; h = height; InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        if (w < 20) return; const int m = Size - 2 * Corner; double l = (IslandWindow.Wide - w) / 2, k = Math.Min(1, h / (Corner - Out)), c = Out + (Corner - Out) * k, tall = h + Out - c, side = Math.Max(0, w + 2 * (Out - c)), top = -7, rest = tall - top;
        if (rest > 0) { dc.DrawImage(Part(0, Corner, Corner, m), new(l - Out, top, c, rest)); dc.DrawImage(Part(Corner, Corner, m, m), new(l - Out + c, top, side, rest)); dc.DrawImage(Part(Size - Corner, Corner, Corner, m), new(l - Out + c + side, top, c, rest)); }
        dc.DrawImage(Part(0, Size - Corner, Corner, Corner), new(l - Out, tall, c, c)); dc.DrawImage(Part(Corner, Size - Corner, m, Corner), new(l - Out + c, tall, side, c)); dc.DrawImage(Part(Size - Corner, Size - Corner, Corner, Corner), new(l - Out + c + side, tall, c, c));
    }
}

sealed class Actor
{
    readonly FrameworkElement view; readonly ScaleTransform scale = new(); readonly TranslateTransform place = new(); readonly double natural; readonly Live fade;
    public readonly Spring X = new(), Y = new(), Size = new();
    public Actor(FrameworkElement view, double natural)
    {
        this.view = view; this.natural = natural; view.RenderTransform = new TransformGroup { Children = { scale, place } }; Canvas.SetLeft(view, IslandWindow.Wide / 2); Canvas.SetTop(view, 0);
        fade = new(0, v => { view.Opacity = v; view.Visibility = v < .004 ? Visibility.Hidden : Visibility.Visible; }, .004);
    }
    public void Aim(Spot to, bool on, Move how) { X.Aim(to.X, how); Y.Aim(to.Y, how); Size.Aim(to.Size, how); view.IsHitTestVisible = on; fade.To(on ? 1 : 0, on ? Move.Fade : Move.Soft, true); }
    public void Jump(Spot to) { X.Jump(to.X); Y.Jump(to.Y); Size.Jump(to.Size); }
    public bool Step(double d) => X.Step(d) | Y.Step(d) | Size.Step(d);
    public void Apply() { place.X = X.X; place.Y = Y.X; scale.ScaleX = scale.ScaleY = Math.Max(.01, Size.X / natural); }
}

sealed partial class IslandWindow : Window
{
    public const double Wide = 560, Tall = 360;
    readonly IslandState state = new();
    readonly Preferences prefs;
    readonly Media media;
    readonly Sound sound;
    readonly LyricsFinder finder;
    readonly ScreenGlass glass;
    readonly Watcher watcher;
    public readonly Theme Theme = new();
    public readonly GlassPane Pane = new(false, 3, 2, 2, 1.4);
    public event Action? SettingsAsked, QuitAsked, PrefsChanged;

    readonly Spring w = new(110), h = new(5), ear = new(0), round = new(3);
    readonly Canvas body = new() { Width = Wide, Height = Tall }, root = new() { Width = Wide, Height = Tall };
    readonly Shadow shade = new();
    readonly Path rim = new() { StrokeThickness = 2.4, IsHitTestVisible = false };
    readonly Image picture = new() { Stretch = Stretch.Fill, IsHitTestVisible = false };
    readonly SolidColorBrush tint = new(Color.FromArgb(235, 40, 44, 60));
    readonly Rectangle colour, line, glow;
    readonly TranslateTransform slide = new();
    readonly Live glassy, hidden;
    readonly Dictionary<Part, Actor> actors = [];
    readonly Dictionary<string, View> views = [];
    readonly Func<double, bool> step;
    WriteableBitmap? bitmap;
    nint handle;
    double scale = 1, dpi = 1, zoom = 1;
    readonly ScaleTransform zooming = new(1, 1);
    Box screen;
    IslandLayout layout = null!;
    bool isFull, isTransparent, fresh, isClosing;

    public IslandWindow(Preferences prefs, Media media, Sound sound, LyricsFinder finder, ScreenGlass glass, Watcher watcher)
    {
        (this.prefs, this.media, this.sound, this.finder, this.glass, this.watcher) = (prefs, media, sound, finder, glass, watcher); weather = new(Dispatcher);
        Title = "Islet"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false;
        Width = Wide; Height = Tall; AllowDrop = true; SnapsToDevicePixels = false; UseLayoutRounding = false; TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        Theme.Set(false);

        Canvas.SetTop(shade, 7);
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.Linear);
        colour = new() { Fill = tint, Width = Wide, Height = Tall, IsHitTestVisible = false }; line = new() { Fill = Theme.Line, Width = Wide, Height = Tall, IsHitTestVisible = false }; glow = new() { Fill = Theme.Glow, Width = Wide, IsHitTestVisible = false };
        rim.Stroke = Theme.Rim; body.Background = Brushes.Transparent;
        foreach (UIElement e in new UIElement[] { picture, colour, glow, line }) body.Children.Add(e);
        MakePages(); MakeActors(); body.Children.Add(rim);
        root.Children.Add(garland); root.Children.Add(shade); root.Children.Add(body); root.RenderTransform = slide; root.LayoutTransform = zooming; Content = root;
        glassy = new(0, v => { picture.Opacity = colour.Opacity = glow.Opacity = rim.Opacity = v; line.Opacity = 1 - v; shade.Opacity = .34 * v; shade.Visibility = v < .01 ? Visibility.Hidden : Visibility.Visible; }, .004);
        hidden = new(0, v => { slide.Y = -70 * v; root.Opacity = 1 - v; root.Visibility = v > .995 ? Visibility.Hidden : Visibility.Visible; }, .004);
        var speck = new Rectangle { Width = 1, Height = 1, Fill = Brushes.Gray, Opacity = .01, IsHitTestVisible = false }; body.Children.Add(speck.At(Wide / 2, 0)); bool odd = false; Motion.Nudge = () => speck.Opacity = (odd = !odd) ? .011 : .01;
        step = Step; Pane.Ready = () => { if (fresh) return; fresh = true; Dispatcher.BeginInvoke(DispatcherPriority.Render, TakeGlass); };
        SourceInitialized += (_, _) => Attach();
    }

    void Attach()
    {
        var source = (HwndSource)PresentationSource.FromVisual(this); handle = source.Handle;
        Native.SetWindowLong(handle, Native.ExStyle, Native.GetWindowLong(handle, Native.ExStyle) | Native.NoActivate | Native.ToolWindow);
        Native.SetWindowDisplayAffinity(handle, 0x11);
        source.AddHook((nint _, int msg, nint _, nint _, ref bool handled) => { if (msg != 0x21) return 0; handled = true; return 3; });
        glass.Add(Pane); Place(); Begin();
    }

    public void Place()
    {
        (screen, dpi) = Native.MainScreen(); zoom = zooming.ScaleX = zooming.ScaleY = prefs.Zoom; scale = dpi * zoom; View.Sharpness = scale; int pw = (int)Math.Round(Wide * scale), ph = (int)Math.Round(Tall * scale), x = screen.Left + (screen.Width - pw) / 2;
        Native.SetWindowPos(handle, -1, x, screen.Top, pw, ph, 0x10);
        lock (Pane.Gate) { Pane.Place(new(x, screen.Top, x + pw, screen.Top + ph), scale); bitmap = null; }
        int half = (int)(55 * scale), middle = screen.Left + screen.Width / 2; watcher.Screen = screen; watcher.Line = new(middle - half, screen.Top, middle + half, screen.Top + Math.Max(4, (int)(6 * scale)));
        glass.Wake();
    }

    void TakeGlass()
    {
#if PROBE
        if (Motion.Without.Contains("glass")) { fresh = false; return; }
#endif
        fresh = false;
        lock (Pane.Gate)
        {
            if (!Pane.HasImage) return; int pw = Pane.Width, ph = Pane.Height;
            if (bitmap == null || bitmap.PixelWidth != pw || bitmap.PixelHeight != ph) { bitmap = new(pw, ph, 96, 96, PixelFormats.Bgr32, null); picture.Source = bitmap; picture.Width = pw * Pane.Step / scale; picture.Height = ph * Pane.Step / scale; }
            bitmap.WritePixels(new(0, 0, pw, ph), Pane.Pixels, pw * 4, 0);
        }
        Tinge();
    }

    void Tinge()
    {
        var t = Pane.Tint; if (glassy.Target == 0) return; Theme.Set(t.IsLight);
        var to = Color.FromArgb((byte)(255 * (Pane.HasImage ? t.Alpha : .93)), (byte)t.Color.R, (byte)t.Color.G, (byte)t.Color.B);
        if (aimed == to) return; aimed = to; tint.BeginAnimation(SolidColorBrush.ColorProperty, new System.Windows.Media.Animation.ColorAnimation(to, TimeSpan.FromSeconds(.3)));
    }
    Color aimed;
    readonly Delay tidy = new();
    public void Tidy() => tidy.Set(5000, () => { if (state.Open == null && !isIn && !isWarm && !Motion.IsBusy) GC.Collect(2, GCCollectionMode.Aggressive, true, true); });

    void SeeGlass(bool warm = false)
    {
        bool open = state.Mode != Mode.Thin, on = !isFull && !isClosing && (open || warm);
#if PROBE
        if (Motion.Without.Contains("capture")) { Pane.Live(false, false); return; }
#endif
        Pane.Live(on, state.Mode is Mode.Open or Mode.Winding or Mode.Drop || Motion.IsBusy);
        if (layout != null) { double lw = Math.Max(150, layout.W), lh = Math.Max(36, layout.H); Pane.LookAt(new((int)((Wide - lw) / 2 * scale), 0, (int)((Wide + lw) / 2 * scale), (int)(lh * scale))); }
        watcher.ReadsBackdrop = !on && !isFull; if (on) glass.Wake();
    }

    static Geometry Shape(double w, double h, double t, double r)
    {
        w = Math.Max(20, w); h = Math.Max(3, h); t = Math.Clamp(t, 0, h / 2); r = Math.Max(0, Math.Min(Math.Max(1, r), Math.Min((h - t) / 1.45, (w - 2 * t) / 2.9)));
        double x = (Wide - w) / 2, l = x + t, e = x + w - t, a = r * 1.45, c = r * .3; var g = new StreamGeometry();
        using (var k = g.Open())
        {
            k.BeginFigure(new(x, 0), true, true); if (t > 0) k.ArcTo(new(l, t), new(t, t), 0, false, SweepDirection.Clockwise, true, false);
            k.LineTo(new(l, h - a), true, false); k.BezierTo(new(l, h - c), new(l + c, h), new(l + a, h), true, false); k.LineTo(new(e - a, h), true, false);
            k.BezierTo(new(e - c, h), new(e, h - c), new(e, h - a), true, false); k.LineTo(new(e, t), true, false); if (t > 0) k.ArcTo(new(x + w, 0), new(t, t), 0, false, SweepDirection.Clockwise, true, false);
        }
        g.Freeze(); return g;
    }

    bool Step(double d)
    {
        bool more = w.Step(d) | h.Step(d) | ear.Step(d) | round.Step(d); foreach (var a in actors.Values) more |= a.Step(d);
        Draw(); if (!more) { SeeGlass(isWarm); if (state.Open == null) Tidy(); } return more;
    }

    void Draw()
    {
        var shape = Shape(w.X, h.X, ear.X, round.X); body.Clip = shape; rim.Data = shape; shade.Set(Math.Max(0, w.X - 2 * ear.X), h.X); glow.Height = Math.Max(1, h.X); garland.Follow(w.X, h.X, ear.X + round.X * .5 + 4);
#if PROBE
        if (!Motion.Without.Contains("actors"))
#endif
        foreach (var a in actors.Values) a.Apply(); PlaceRuler(Math.Max(IslandLayout.ClockHeight, h.X));
    }

    void Render(Move how)
    {
        KeepClock(); string face = Face(); digits.Set(face, state.Clock is { IsUp: false } && state.Pull == null);
        var mode = state.Mode; digits.IsSmall = mode is not (Mode.Open or Mode.Winding);
        layout = new(state, digits.Wide(), languages.Width + 28 + 28 + 14);
        w.Aim(layout.W, how); h.Aim(layout.H, how); garland.Push(layout.W); ear.Aim(layout.Ear, how); round.Aim(layout.Radius, how);
        foreach (var (part, actor) in actors) actor.Aim(layout[part], layout.Shows(part), how);
#if PROBE
        if (!Motion.Without.Contains("views"))
#endif
        ShowViews(mode); glassy.To(mode == Mode.Thin ? 0 : 1, mode == Mode.Thin ? new(.3, 1) : new(.14, 1), true);
        hidden.To(isFull || isClosing ? 1 : 0, Move.Close, true);
        if (Motion.IsReduced) { w.Jump(layout.W); h.Jump(layout.H); ear.Jump(layout.Ear); round.Jump(layout.Radius); foreach (var (part, actor) in actors) actor.Jump(layout[part]); Draw(); }
        else Motion.Run(step);
        SeeGlass(isWarm); if (glassy.Target == 1) Tinge(); Pace(); PaceLights();
    }

    public void Front(bool full, bool maximized)
    {
        state.IsMaximized = maximized; if (full == isFull) { Native.SetWindowPos(handle, -1, 0, 0, 0, 0, 0x13); return; }
        isFull = full; if (full) { state.Open = null; state.IsPeeking = false; } Render(Move.Close);
        if (!full) Native.SetWindowPos(handle, -1, 0, 0, 0, 0, 0x13);
    }

    public void Backdrop(bool light) { if (state.Mode == Mode.Thin) Theme.Set(light); }

    bool Inside(double x, double y, double more = 0) => Math.Abs(x) <= w.X / 2 + more && y >= -2 && y <= h.X + more;

    void LetThrough(bool through)
    {
        if (through == isTransparent) return; isTransparent = through; int style = Native.GetWindowLong(handle, Native.ExStyle);
        Native.SetWindowLong(handle, Native.ExStyle, through ? style | Native.Transparent : style & ~Native.Transparent);
    }
}
