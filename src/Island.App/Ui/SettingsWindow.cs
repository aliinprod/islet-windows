using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Island.App.Services;
using Island.Core;

namespace Island.App.Ui;

sealed class SettingsWindow : Window
{
    const double W = 780, H = 540, Edge = 30;
    bool isDone;
    static readonly (string Name, string Icon)[] Tabs = [("General", "cog"), ("Island", "island"), ("Shelf", "tray"), ("Music", "note"), ("Online", "globe")];
    readonly Preferences prefs; readonly ScreenGlass glass; readonly Theme theme = new(); readonly GlassPane pane = new(true, 6, 4, 3, 1.8);
    readonly Image picture = new() { Stretch = Stretch.Fill, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    readonly SolidColorBrush tint = new(Color.FromArgb(240, 60, 64, 84));
    readonly List<(FrameworkElement Page, Live Fade)> pages = []; readonly List<Tap> tabs = []; readonly TextBlock head; readonly Live mark, show;
    readonly List<(Switch View, Func<bool> Get)> switches = [];
    readonly StackPanel music = new(); readonly TextBlock volumeNote, weatherNote, claudeNote; readonly IslandWindow island; readonly TextBlock fireworks; bool claudeFailed;
    WriteableBitmap? bitmap; double scale = 1; int tab; bool fresh, leaving;
    public event Action? Changed, QuitAsked;
    public Func<bool>? KeysFree;

    public SettingsWindow(Preferences prefs, ScreenGlass glass, IslandWindow island)
    {
        this.prefs = prefs; this.glass = glass; this.island = island; var T = theme; T.Set(false);
        Title = "Islet Settings"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ResizeMode = ResizeMode.CanMinimize; Width = W + 2 * Edge; Height = H + 2 * Edge; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.Linear);

        head = Look.Text("", 21, T.Text, FontWeights.Bold); volumeNote = Look.Text("Another app already uses the volume keys, so Windows shows its popup.", 12.5, T.Text, null, .78, true); volumeNote.Margin = new(15, 8, 15, 0); volumeNote.Show(false);
        var pill = new Border { Height = 38, Width = 178, CornerRadius = new(10), Background = T.Fill2, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; var slide = new TranslateTransform(); pill.RenderTransform = slide; mark = new(0, v => slide.Y = v, .05);
        var list = new StackPanel(); for (int i = 0; i < Tabs.Length; i++)
        {
            int n = i; var (name, icon) = Tabs[i]; var row = Look.Row(new Glyph(icon, 18, T.Text).Middle(), Look.Text(name, 14.5, T.Text, FontWeights.Medium).Margin(11, 0, 0, 1).Middle()); row.Width = 156;
            var t = new Tap(row, 178, 38, 10, null, T.Fill0, name, () => Go(n), true) { Deep = .98, Margin = new(0, 0, 0, 2), HorizontalAlignment = HorizontalAlignment.Left }; tabs.Add(t); list.Children.Add(t);
        }
        var side = new Grid { Width = 200, HorizontalAlignment = HorizontalAlignment.Left, Children = { Look.Text("Settings", 13, T.Text, FontWeights.Medium, .78).At(0, 0).Margin(22, 20), new Grid { Margin = new(11, 58, 11, 0), Children = { pill, list } }, Look.Text("Islet " + About.Version, 12.5, T.Text, null, .78).Margin(22, 0, 0, 16) } }; ((FrameworkElement)side.Children[2]).VerticalAlignment = VerticalAlignment.Bottom;

        var right = new Grid { Margin = new(200, 0, 0, 0), Children = { new Border { Background = T.Pane, BorderBrush = T.Fill, BorderThickness = new(1, 0, 0, 0) } } };
        var quit = Tap.Pill(T, null, "Quit", () => QuitAsked?.Invoke(), 30, 15, 13, true);
        var party = Tap.Pill(T, null, "Show", island.ToggleCelebration, 30, 15, 13, true); fireworks = (TextBlock)((StackPanel)party.Content).Children[0]; claudeNote = Foot(""); claudeNote.Show(false); weatherNote = Foot("");
        Add(right, Card(Row("Open at startup", null, () => Startup.IsOn, v => Startup.IsOn = v)), Card(Line("Size", "Small matches a Mac.", Choice(["Small", "Medium", "Large"], () => prefs.Size, v => prefs.Size = v))), Card(Row("New Year", "Lights and snow from 15 December to 7 January, and fireworks at midnight.", () => prefs.ShowsNewYear, v => prefs.ShowsNewYear = v), Line("Fireworks", "A click anywhere ends them.", party)), Card(Line("Quit Islet", null, quit)), Foot("The island is gone until you open Islet again."));
        Add(right, Card(Row("Calls", "How long you’ve been talking, and a microphone button.", () => prefs.ShowsCalls, v => prefs.ShowsCalls = v), Row("Pull down for a timer", "The further you pull, the more minutes it gets.", () => prefs.WindsClock, v => prefs.WindsClock = v)),
            Card(Row("Volume", "Shown in the island instead of the Windows popup.", () => prefs.TakesVolumeKeys, v => prefs.TakesVolumeKeys = v), Row("Keyboard language", "Appears when you switch it, and for Caps Lock.", () => prefs.ShowsKeyboard, v => prefs.ShowsKeyboard = v)), volumeNote,
            Card(Row("Claude is done", "Claude Code tells the island when it has finished or needs an answer.", () => ClaudeLine.IsOn, v => claudeFailed = !ClaudeLine.Turn(v))), claudeNote);
        Add(right, Card(Row("Drop files on the island", "The left side shares them, the right side keeps them on the shelf.", () => prefs.TakesFiles, v => prefs.TakesFiles = v)),
            Card(Row("Catch screenshots", "New ones wait on the shelf, ready to drag anywhere.", () => prefs.CatchesScreenshots, v => prefs.CatchesScreenshots = v), Row("Catch downloads", "Finished ones wait there too.", () => prefs.CatchesDownloads, v => prefs.CatchesDownloads = v)), Foot("Files stay in their folders. The shelf only remembers where they are."));
        Add(right, Card(music), Foot("Any app follows whatever starts playing. Pick one, and the island ignores the rest."), Card(Row("Lyrics in the island", "The line being sung stays in view while the island is closed.", () => prefs.PinsLyrics, v => prefs.PinsLyrics = v)), Foot("Lyrics come from lrclib.net. Only the title, artist, album and length are sent."));
        Add(right, Card(Row("Weather", "Next to the buttons of the open island.", () => prefs.ShowsWeather, v => prefs.ShowsWeather = v), Line("City", null, Field(() => prefs.City ?? WeatherStation.Guess ?? "", v => prefs.City = v.Trim().Length == 0 || v.Trim() == WeatherStation.Guess ? null : v.Trim()))), weatherNote,
            Card(Row("Song search", SongSearch.IsThere ? "Finds a song or an artist and plays it. Yandex Music stays where it is." : "Needs the Yandex Music app.", () => prefs.SearchesSongs && SongSearch.IsThere, v => prefs.SearchesSongs = v && SongSearch.IsThere)), Foot("Yandex Music is asked for the words you type, without your account."));
        right.Children.Add(head.Margin(28, 14)); head.VerticalAlignment = VerticalAlignment.Top;
        var x = new Tap(new Glyph("x", 15, T.Text), 50, 38, 0, null, new SolidColorBrush(Color.FromRgb(196, 43, 28)), "Close settings", Leave, true) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Deep = 1 };
        x.MouseEnter += (_, _) => ((Glyph)x.Content).Brush = Theme.White; x.MouseLeave += (_, _) => ((Glyph)x.Content).Brush = T.Text; right.Children.Add(x);

        var bar = new Border { Background = Brushes.Transparent, Height = 58, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 0, 50, 0) }; bar.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        var inner = new Grid { Clip = new RectangleGeometry(new Rect(0, 0, W, H), 16, 16), Children = { picture, new Border { Background = tint }, bar, side, right } }; side.Children[0].IsHitTestVisible = false; side.Background = null; right.Children.Insert(1, new Border { Background = Brushes.Transparent, Height = 58, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 0, 50, 0) }); right.Children[1].MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        var edge = new Border { CornerRadius = new(16), BorderBrush = T.Rim2, BorderThickness = new(1), IsHitTestVisible = false };
        var card = new Grid { Margin = new(Edge), Children = { new Border { Background = Brushes.Black, CornerRadius = new(16), Opacity = .34, IsHitTestVisible = false, Effect = new BlurEffect { Radius = 26, RenderingBias = RenderingBias.Performance }, RenderTransform = new TranslateTransform(0, 5) }, inner, edge } };
        var size = new ScaleTransform(1, 1); card.RenderTransform = size; card.RenderTransformOrigin = new(.5, .5); Content = card;
        show = new(0, v => { card.Opacity = Math.Clamp(v, 0, 1); size.ScaleX = size.ScaleY = .95 + .05 * v; if (leaving && v <= .01) { leaving = false; pane.Live(false, false); glass.Remove(pane); isDone = true; Close(); } }, .004);

        pane.Ready = () => { if (fresh) return; fresh = true; Dispatcher.BeginInvoke(DispatcherPriority.Render, TakeGlass); };
        SourceInitialized += (_, _) => { Native.SetWindowDisplayAffinity(new WindowInteropHelper(this).Handle, 0x11); glass.Add(pane); };
        LocationChanged += (_, _) => Follow(); DpiChanged += (_, _) => Dispatcher.BeginInvoke(Follow); KeyDown += (_, e) => { if (e.Key == Key.Escape) Leave(); };
        PreviewKeyDown += (_, e) => { int d = e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : 0; if (d != 0 && tabs.Any(t => t.IsKeyboardFocused)) { Go((tab + d + tabs.Count) % tabs.Count); tabs[tab].Focus(); e.Handled = true; } };
        Closing += (_, e) => { if (!isDone && Application.Current?.MainWindow != null) { e.Cancel = true; Leave(); } };
        Go(0);
    }

    TextBlock Foot(string text) { var t = Look.Text(text, 12.5, theme.Text, null, .78, true); t.Margin = new(15, 8, 15, 0); return t; }
    Border Card(params FrameworkElement[] rows)
    {
        var p = new StackPanel(); for (int i = 0; i < rows.Length; i++) { if (i > 0) p.Children.Add(new Border { Height = 1, Background = theme.Fill, Margin = new(15, 0, 0, 0) }); p.Children.Add(rows[i]); }
        return new() { CornerRadius = new(14), Background = theme.Fill0, BorderBrush = theme.Fill0, BorderThickness = new(1), Child = p, Tag = "card" };
    }
    Grid Line(string title, string? note, FrameworkElement end)
    {
        var words = new StackPanel { Margin = new(0, 0, 70, 0), Children = { Look.Text(title, 14.5, theme.Text) } }; if (end is Border) words.Margin = new(0, 0, 215, 0); if (note != null) words.Children.Add(Look.Text(note, 12.5, theme.Text, null, .78, true).Margin(0, 2)); words.Middle(); end.HorizontalAlignment = HorizontalAlignment.Right; end.Middle();
        return new() { MinHeight = 50, Background = Brushes.Transparent, Children = { new Grid { Margin = new(15, 10, 15, 10), Children = { words, end } } } };
    }
    Border Field(Func<string> get, Action<string> set)
    {
        var box = new TextBox { Text = get(), FontSize = 14, FontFamily = Look.Font, Foreground = theme.Text, CaretBrush = theme.Text, SelectionBrush = Theme.Blue, Background = Brushes.Transparent, BorderThickness = new(0), MaxLength = 60, VerticalContentAlignment = VerticalAlignment.Center, FocusVisualStyle = null, Template = new ControlTemplate(typeof(TextBox)) { VisualTree = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost") } };
        System.Windows.Automation.AutomationProperties.SetName(box, "City"); void Done() { if (box.Text != get()) { set(box.Text); Changed?.Invoke(); } box.Text = get(); }
        box.LostKeyboardFocus += (_, _) => Done(); box.KeyDown += (_, e) => { if (e.Key != Key.Enter) return; e.Handled = true; Done(); Keyboard.ClearFocus(); }; choices.Add(() => { if (!box.IsKeyboardFocused) box.Text = get(); });
        var edge = new Border { Width = 200, Height = 32, CornerRadius = new(9), Background = theme.Fill, BorderBrush = theme.Fill, BorderThickness = new(1), Padding = new(10, 0, 8, 1), Child = box }; box.GotKeyboardFocus += (_, _) => edge.BorderBrush = Theme.Blue; box.LostKeyboardFocus += (_, _) => edge.BorderBrush = theme.Fill; edge.MouseLeftButtonDown += (_, e) => { e.Handled = true; box.Focus(); }; return edge;
    }
    readonly List<Action> choices = [];
    Border Choice(string[] names, Func<int> get, Action<int> set)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal }; var backs = new List<Border>();
        for (int i = 0; i < names.Length; i++)
        {
            int n = i; var back = new Border { Background = theme.Fill2, CornerRadius = new(7) }; backs.Add(back); var word = Look.Text(names[i], 13, theme.Text, FontWeights.Medium); word.HorizontalAlignment = HorizontalAlignment.Center;
            row.Children.Add(new Tap(new Grid { Width = 66, Height = 28, Children = { back, word.Middle() } }, 66, 28, 7, null, theme.Fill0, names[i], () => { set(n); Changed?.Invoke(); Sync(); }, true) { Deep = .96 });
        }
        void Show() { for (int i = 0; i < backs.Count; i++) backs[i].Visibility = get() == i ? Visibility.Visible : Visibility.Hidden; }
        choices.Add(Show); Show(); return new() { Background = theme.Fill0, CornerRadius = new(9), Padding = new(2), Child = row };
    }
    Grid Row(string title, string? note, Func<bool> get, Action<bool> set)
    {
        var s = new Switch(theme, get(), title, v => { set(v); Changed?.Invoke(); Sync(); }); switches.Add((s, get)); var row = Line(title, note, s);
        row.MouseLeftButtonUp += (_, e) => { if (e.OriginalSource is DependencyObject o && (o == s || s.IsAncestorOf(o))) return; set(!get()); Changed?.Invoke(); Sync(); }; return row;
    }
    void Add(Grid host, params FrameworkElement[] all)
    {
        var p = new StackPanel { Margin = new(26, 68, 26, 26) }; for (int i = 0; i < all.Length; i++) { if (i > 0 && all[i].Tag as string == "card") all[i].Margin = new(0, 19, 0, 0); p.Children.Add(all[i]); }
        var fade = new Live(0, v => { p.Opacity = v; p.Visibility = v < .004 ? Visibility.Collapsed : Visibility.Visible; }, .004); pages.Add((p, fade)); host.Children.Add(p);
    }

    public void Sync()
    {
        var sky = island.Weather; fireworks.Text = island.IsCelebrating ? "Stop" : "Show"; claudeNote.Text = "Claude Code’s settings can’t be read or changed, so they stay as they were."; claudeNote.Show(claudeFailed);
        weatherNote.Text = (prefs.ShowsWeather ? sky.Trouble ?? (sky.Now is { } now ? $"{sky.Where}, {now.Text(WeatherStation.IsFahrenheit)} now. " : "Asking… ") : "") + (prefs.ShowsWeather && sky.Trouble != null ? "" : "open-meteo.com is only told the city, and only while this is on.");
        foreach (var c in choices) c(); foreach (var (view, get) in switches) view.Sync(get()); volumeNote.Show(prefs.TakesVolumeKeys && KeysFree?.Invoke() == false);
    }

    void Go(int to) { tab = to; head.Text = Tabs[to].Name; mark.To(to * 40, new(.3, 1)); for (int i = 0; i < pages.Count; i++) { pages[i].Fade.To(i == to ? 1 : 0, new(i == to ? .22 : .14, 1), true); pages[i].Page.IsHitTestVisible = i == to; } if (to == 3) ShowPlayers(); }

    void ShowPlayers()
    {
        music.Children.Clear(); var grid = new UniformGrid { Columns = 3, Margin = new(-5, 11, -5, 0) }; var T = theme;
        void One(string? id, string name, FrameworkElement icon)
        {
            bool on = prefs.Player == id; var label = Look.Text(name, 13, T.Text, FontWeights.Medium, on ? 1 : .78).Margin(6, 8, 6); label.TextAlignment = TextAlignment.Center; icon.HorizontalAlignment = HorizontalAlignment.Center;
            var c = Look.Column(icon, label); c.Width = 146; grid.Children.Add(new Tap(c, double.NaN, 96, 13, on ? T.Fill2 : null, T.Fill0, name, () => { prefs.Player = id; Changed?.Invoke(); ShowPlayers(); }, true) { Margin = new(5), Deep = .95 });
        }
        One(null, "Any app", new Glyph("wave", 34, T.Text).Margin(0, 4, 0, 4));
        foreach (var id in prefs.KnownPlayers.Take(prefs.Player is { } p && !prefs.KnownPlayers.Take(2).Contains(p) ? 1 : 2).Concat(prefs.Player is { } q && !prefs.KnownPlayers.Take(2).Contains(q) ? [q] : []))
        {
            var (name, picture) = Shell.App(id); FrameworkElement icon = new Border { Width = 42, Height = 42, CornerRadius = new(11), Background = new LinearGradientBrush(Color.FromRgb(255, 106, 136), Color.FromRgb(240, 50, 90), 90), Child = new Glyph("note", 25, Theme.White) };
            if (picture != null) { var i = new Image { Source = picture, Width = 42, Height = 42 }; RenderOptions.SetBitmapScalingMode(i, BitmapScalingMode.HighQuality); icon = i; } One(id, name, icon);
        }
        var all = new StackPanel { Margin = new(15, 13, 15, 10), Children = { Look.Text("Show music from", 14.5, T.Text), grid } }; if (prefs.KnownPlayers.Count == 0) all.Children.Add(Look.Text("Apps appear here once they have played something.", 12.5, T.Text, null, .78, true).Margin(0, 6)); music.Children.Add(all);
    }

    void Follow()
    {
        if (PresentationSource.FromVisual(this) is not HwndSource s || !IsVisible) return; Native.GetWindowRect(s.Handle, out var r); scale = VisualTreeHelper.GetDpi(this).DpiScaleX; int e = (int)(Edge * scale);
        var at = new Box(r.Left + e, r.Top + e, r.Left + e + (int)(W * scale), r.Top + e + (int)(H * scale)); pane.Place(at, scale); pane.LookAt(new(0, 0, at.Width, at.Height)); glass.Wake();
    }

    void TakeGlass()
    {
        fresh = false; lock (pane.Gate)
        {
            if (!pane.HasImage) return; int pw = pane.Width, ph = pane.Height; if (bitmap == null || bitmap.PixelWidth != pw || bitmap.PixelHeight != ph) { bitmap = new(pw, ph, 96, 96, PixelFormats.Bgr32, null); picture.Source = bitmap; picture.Width = W + 6; picture.Height = H + 6; }
            bitmap.WritePixels(new(0, 0, pw, ph), pane.Pixels, pw * 4, 0);
        }
        var t = pane.Tint; theme.Set(t.IsLight); var to = Color.FromArgb((byte)(255 * t.Alpha), (byte)t.Color.R, (byte)t.Color.G, (byte)t.Color.B); if (to == aimed) return; aimed = to; tint.BeginAnimation(SolidColorBrush.ColorProperty, new System.Windows.Media.Animation.ColorAnimation(to, TimeSpan.FromSeconds(.3)));
    }
    Color aimed;

    public void Open() { leaving = false; if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Sync(); if (tab == 3) ShowPlayers(); pane.Live(true, false); Follow(); Activate(); show.To(1, new(.36, .86), true); }
    void Leave() { if (leaving || !IsVisible) return; leaving = true; show.To(0, new(.18, 1), true); }
    public void Go(string name) => Go(Array.FindIndex(Tabs, t => t.Name == name));
#if PROBE
    public FrameworkElement Card0 => (FrameworkElement)Content;
    public GlassPane Pane0 => pane;
#endif
}
