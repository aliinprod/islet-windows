using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Island.App.Services;
using Island.Core;
using Page = Island.Core.Page;

namespace Island.App.Ui;

sealed partial class IslandWindow
{
    Marquee title = null!; TextBlock artist = null!, passed = null!, left = null!, nothing = null!, timerTip = null!, callTime = null!, callName = null!, smallCall = null!, ended = null!, wordText = null!, powerText = null!, ringText = null!, earsName = null!, earsText = null!, caughtName = null!, caughtText = null!, shelfAll = null!, zoneText = null!, count = null!;
    Glyph playIcon = null!, pinIcon = null!, outIcon = null!, levelIcon = null!, headLevelIcon = null!, headSmall = null!, wordIcon = null!, capsIcon = null!, micIcon = null!, smallMicIcon = null!, callTabIcon = null!, timerTabIcon = null!, smallPhone = null!;
    Border micPlate = null!, smallMicPlate = null!, smallDot = null!, countPlate = null!, zoneShare = null!, zoneShelf = null!, cover = null!, flyer = null!;
    Rectangle zoneFrame = null!, batteryFill = null!;
    Tap pin = null!, callTab = null!, timerTab = null!, shelfTab = null!, settingsTab = null!, addMinute = null!, pause = null!, cancel = null!, stopwatch = null!, goTo = null!, sharePill = null!;
    Glyph pauseIcon = null!;
    Scrubber scrub = null!;
    LyricsBoard board = null!;
    LyricsTicker ticker = null!;
    Languages languages = null!, headLanguages = null!;
    LevelBar level = null!, headLevel = null!;
    Digits digits = null!;
    Bars bars = null!;
    Ring ring = null!;
    Ruler ruler = null!;
    StackPanel tiles = null!, timerButtons = null!, shelfBar = null!, headLevelRow = null!;
    Grid emptyShelf = null!;
    Canvas strip = null!, timerPage = null!;
    Live stripX = null!, bellTurn = null!;
    Grid smallMic = null!;
    readonly TranslateTransform flyPlace = new(); readonly ScaleTransform flySize = new(1, 1);
    Live flyX = null!, flyY = null!, flyS = null!, flyO = null!;

    View Put(string name, FrameworkElement root, double width) { var v = new View(root, width); views[name] = v; body.Children.Add(root); v.Root.IsHitTestVisible = false; return v; }
    Tap Small(string icon, double size, string name, Action click, double w = 34, double h = 34) => new(new Glyph(icon, size, Theme.Text), w, h, h / 2, null, Theme.Fill, name, click) { Deep = .86 };
    FrameworkElement Wing(double width, double pad, params UIElement[] all)
    {
        var d = new DockPanel { Width = width - 2 * pad, Height = 36, LastChildFill = true, Margin = new(pad, 0, pad, 0) };
        foreach (FrameworkElement e in all) { DockPanel.SetDock(e, e.Tag as string == "right" ? Dock.Right : Dock.Left); e.Middle(); d.Children.Add(e); }
        return new Grid { Width = width, Children = { d } };
    }
    static T Right<T>(T e) where T : FrameworkElement { e.Tag = "right"; return e; }
    Grid Card(FrameworkElement? leading, FrameworkElement middle, double from, params FrameworkElement[] trailing)
    {
        var d = new DockPanel { Margin = new(from, 0, 32, 0), Height = 84 }; if (leading != null) { leading.Middle(); d.Children.Add(leading.Margin(0, 0, 14)); }
        foreach (var t in trailing.Reverse()) { DockPanel.SetDock(t, Dock.Right); d.Children.Add(t.Middle().Margin(10)); } d.Children.Add(middle.Middle()); return new Grid { Width = 428, Height = 84, Children = { d } };
    }

    void MakePages()
    {
        var T = Theme; const double W = IslandLayout.OpenWidth; var semi = FontWeights.SemiBold;

        MakeExtraPages(); title = new(17, T.Text, 290, 25); artist = Look.Text("", 14, T.Text, null, .78);
        passed = Look.Text("", 12, T.Text, semi, .78).Tabular(); left = Look.Text("", 12, T.Text, semi, .78).Tabular(); left.TextAlignment = TextAlignment.Right; scrub = new(T);
        scrub.Moving += v => { if (media.Track is { } t) ShowTime(v * t.Length); }; scrub.Dropped += v => { if (media.Track is { } t) SeekTo(v * t.Length); Settle(); };
        playIcon = new("pause", 31, T.Text); pinIcon = new("quote", 19, T.Text); outIcon = new("vol", 19, T.Text);
        pin = new(pinIcon, 34, 34, 17, null, T.Fill, "Lyrics in the island", () => { prefs.PinsLyrics = !prefs.PinsLyrics; PrefsChanged?.Invoke(); }) { Deep = .86, IsQuiet = true };
        heart = new(heartIcon = new("heart-off", 19, T.Text), 34, 34, 17, null, T.Fill, "Like in Yandex Music", Like) { Deep = .8, IsQuiet = true };
        board = new(T, W, 116); board.Chosen += s => { if (!moved) SeekTo(s); };
        Put("player", Look.Page(W, 306, title.At(130, 47, 290), artist.At(130, 70, 290), passed.At(32, 111, 40), scrub.At(75, 107, W - 150), left.At(W - 72, 111, 40),
            pin.At(24, 138), heart.At(60, 138), Small("prev", 25, "Previous", () => { media.Previous(); }, 46, 40).At(W / 2 - 23 - 62, 135), new Tap(playIcon, 46, 40, 20, null, T.Fill, "Play or pause", TogglePlay) { Deep = .86 }.At(W / 2 - 23, 135), Small("next", 25, "Next", () => { media.Next(); }, 46, 40).At(W / 2 - 23 + 62, 135),
            new Tap(outIcon, 34, 34, 17, null, T.Fill, "Sound output", ShowOutputs) { Deep = .86, IsQuiet = true }.At(W - 58, 138), board.At(0, 180)), W);

        nothing = Look.Text("Play something in any app", 14, T.Text, null, .78);
        Put("none", Look.Page(W, 112, new Border { Width = 46, Height = 46, CornerRadius = new(12), Background = T.Fill, Child = new Glyph("note", 24, T.Text) }.At(32, 44), Look.Text("Nothing playing", 17, T.Text, semi).At(92, 44), nothing.At(92, 67, 340)), W);

        timerTip = Look.Text("Pull the island down\nor pick a time below", 13, T.Text, null, .78, true); timerTip.TextAlignment = TextAlignment.Right; timerTip.Middle(); ruler = new(T);
        stopwatch = Tap.Round(T, "timer", "Start the stopwatch", () => StartAt(0), true); pauseIcon = new("pause", 21, Theme.Black); pause = new(pauseIcon, 43, 43, 21.5, Theme.Orange, T.Fill2, "Pause", TogglePause);
        cancel = Tap.Round(T, "x", "Cancel the timer", () => { state.Clock = null; Render(Move.Open); }); addMinute = new(Look.Text("+1", 15, T.Text, semi), 43, 43, 21.5, T.Fill, T.Fill2, "One more minute", AddMinute);
        timerButtons = Look.Row(timerTip, addMinute.Margin(9), stopwatch.Margin(14), pause.Margin(9), cancel.Margin(9)); timerButtons.FlowDirection = FlowDirection.LeftToRight;
        var buttons = new Grid { Width = 330, Height = 43, Children = { timerButtons } }; timerButtons.HorizontalAlignment = HorizontalAlignment.Right;
        ruler.Pointed += Point; ruler.Chosen += s => StartAt(s);
        timerPage = Look.Page(W, 270, buttons.At(W - 32 - 330, 46), ruler.At(32, 122, W - 64)); Put("timer", timerPage, W);

        tiles = Look.Row(); strip = new Canvas { Width = W - 12, Height = 90, ClipToBounds = true, Background = Brushes.Transparent, Children = { tiles } };
        strip.OpacityMask = new LinearGradientBrush([new(Colors.Transparent, 0), new(Colors.Black, .04), new(Colors.Black, .96), new(Colors.Transparent, 1)], 0);
        var run = new TranslateTransform(); tiles.RenderTransform = run; stripX = new(16, v => run.X = v, .05); strip.MouseWheel += (_, e) => { e.Handled = true; Roll(stripX.Target + e.Delta * .8); };
        shelfAll = Look.Text("", 12.5, T.Text, semi); shelfAll.Middle(); var all = new Tap(Look.Row(new Glyph("tray", 14, T.Text).Margin(0, 0, 6), shelfAll).Margin(12, 0, 12, 1), double.NaN, 28, 14, T.Fill, T.Fill2, "All files", () => { }); DragsFrom(all, () => [.. prefs.Shelf]);
        sharePill = Tap.Pill(T, "share", "Share", () => Share([.. prefs.Shelf])); shelfBar = Look.Row(sharePill, Tap.Pill(T, "x", "Clear", () => { prefs.Shelf.Clear(); ShelfChanged(); }).Margin(7));
        var bar = new Grid { Width = W - 52, Height = 28, Children = { all, shelfBar } }; all.HorizontalAlignment = HorizontalAlignment.Left; shelfBar.HorizontalAlignment = HorizontalAlignment.Right;
        emptyShelf = new Grid { Width = W - 56, Height = 124, Children = { new Rectangle { Stroke = T.Dim, StrokeThickness = 1.6, StrokeDashArray = [3.4, 3], RadiusX = 21, RadiusY = 21 }, Look.Column(new Glyph("tray", 24, T.Text) { Opacity = .75 }, Look.Text("The shelf is empty", 15, T.Text, semi).Margin(0, 3), Look.Text("Drag a file to the island and it waits here", 14, T.Text, null, .78)) } };
        var inside = (StackPanel)emptyShelf.Children[1]; inside.VerticalAlignment = VerticalAlignment.Center; foreach (FrameworkElement e in inside.Children) e.HorizontalAlignment = HorizontalAlignment.Center;
        shelfParts = [strip, bar]; Put("shelf", Look.Page(W, 186, strip.At(6, 42), bar.At(26, 140), emptyShelf.At(28, 44)), W);

        callTime = Look.Text("0:00", 30, T.Text, FontWeights.Medium).Tabular(); callName = Look.Text("", 14, T.Text, null, .78); micIcon = new("mic", 22, T.Text); micPlate = new() { Width = 43, Height = 43, CornerRadius = new(21.5), Background = T.Fill2, Child = micIcon };
        goTo = Tap.Round(T, "go", "Go to call", () => { if (state.Call is { } c) { Close(); Calls.BringForward(c.App); } });
        Put("call", Look.Page(W, 138, new Border { Width = 52, Height = 52, CornerRadius = new(14), Background = Theme.Green, Child = new Glyph("phone", 30, Theme.White) }.At(32, 52), callTime.At(98, 46), callName.At(98, 86, 260),
            goTo.At(W - 32 - 98, 56), new Tap(micPlate, 43, 43, 21.5, null, Brushes.Transparent, "Mute microphone", ToggleMute).At(W - 32 - 43, 56)), W);

        callTabIcon = new("phone", 17, T.GreenInk); timerTabIcon = new("timer", 17, T.Text); count = Look.Text("", 10, T.Inverse, FontWeights.Bold); count.HorizontalAlignment = HorizontalAlignment.Center; count.Middle();
        countPlate = new() { MinWidth = 14, Height = 14, CornerRadius = new(7), Background = T.Text, Child = count, Padding = new(3.5, 0, 3.5, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 1, 1, 0) };
        Tap Tab(FrameworkElement icon, string name, Action go) => new(icon, 32, 30, 15, null, T.Fill, name, go) { Deep = .86, IsQuiet = true };
        callTab = Tab(callTabIcon, "Call", () => Turn(Page.Call)); timerTab = Tab(timerTabIcon, "Timer", () => Turn(Page.Timer)); shelfTab = Tab(new Grid { Width = 32, Height = 30, Children = { new Glyph("tray", 17, T.Text), countPlate } }, "Shelf", () => Turn(Page.Shelf)); settingsTab = Tab(new Glyph("gear", 17, T.Text), "Settings", () => { Close(); SettingsAsked?.Invoke(); });
        searchTab = Tab(new Glyph("search", 17, T.Text), "Search Yandex Music", () => Turn(Page.Search));
        var tabs = Look.Row(searchTab, callTab, timerTab, shelfTab, settingsTab); tabs.HorizontalAlignment = HorizontalAlignment.Right; Put("tabs", new Grid { Height = 36, Children = { weatherRow.Middle(), tabs.Middle().Margin(0, 0, 24) } }, W);

        headSmall = headLevelIcon = new("vol", 18, T.Text); headLevel = new(T) { Width = 76, Margin = new(8, 0, 0, 0) }; headLevel.Middle(); headLanguages = new(T); headLanguages.Middle(); headLevelRow = Look.Row(headLevelIcon, headLevel);
        var head = new Grid { Height = 36, Children = { headLevelRow, headLanguages } }; foreach (FrameworkElement e in head.Children) { e.HorizontalAlignment = HorizontalAlignment.Right; e.Middle(); e.Margin = new(0, 0, 26, 0); } Put("head", head, W);

        ticker = new(T, 336, 26); Put("lyric", Look.Page(424, 40, ticker.At(46, 7)), 424);
        levelIcon = new("vol", 18, T.Text); level = new(T) { Margin = new(10, 0, 0, 0) }; Put("level", Wing(264, 18, levelIcon, level), 264);
        languages = new(T); languages.Set(["EN"], 0); capsIcon = new("caps", 18, T.Text); Put("keyboard", new Grid { Height = 36, Children = { languages, capsIcon } }, 226); languages.HorizontalAlignment = HorizontalAlignment.Left; languages.Middle().Margin(14); capsIcon.HorizontalAlignment = HorizontalAlignment.Right; capsIcon.Middle().Margin(0, 0, 14);
        powerText = Look.Text("", 13.5, T.Text, semi).Tabular(); batteryFill = new() { Fill = Theme.Green, RadiusX = 2, RadiusY = 2, HorizontalAlignment = HorizontalAlignment.Left, Height = 9.6 };
        var battery = new Border { Width = 27, Height = 14, CornerRadius = new(4), BorderThickness = new(1.2), BorderBrush = T.Dim, Padding = new(1), Child = batteryFill, Margin = new(9, 0, 0, 0) };
        Put("power", Wing(280, 18, new Glyph("bolt", 18, T.Text), Right(battery), Right(powerText), Look.Text("Charging", 13.5, T.Text, semi).Margin(10)), 280);
        wordIcon = new("ok", 18, T.Text); wordText = Look.Text("", 13.5, T.Text, semi); Put("word", Wing(280, 18, wordIcon, wordText.Margin(10)), 280);

        var bell = new Glyph("bell", 24, Theme.Black) { HorizontalAlignment = HorizontalAlignment.Center, RenderTransformOrigin = new(.5, .1) }; var swing = new RotateTransform(); bell.RenderTransform = swing; bellTurn = new(0, v => swing.Angle = v, .05);
        ringText = Look.Text("", 14, T.Text, null, .78);
        Put("ring", Card(new Border { Width = 40, Height = 40, CornerRadius = new(20), Background = Theme.Orange, Child = bell }, Look.Column(Look.Text("Time's up", 16, T.Text, semi), ringText), 32,
            new Tap(Look.Text("+1", 15, T.Text, semi), 43, 43, 21.5, T.Fill, T.Fill2, "One more minute", AddMinute), Tap.Round(T, "ok", "Stop", Quiet, true)), 428);
        earsName = Look.Text("", 16, T.Text, semi); earsText = Look.Text("", 14, T.Text, null, .78).Tabular(); Put("ears", Card(new Glyph("ears", 34, T.Text), Look.Column(earsName, earsText), 32), 428);
        caughtName = Look.Text("", 16, T.Text, semi); caughtText = Look.Text("", 14, T.Text, null, .78); Put("caught", Card(null, Look.Column(caughtName, caughtText), 100), 428);

        zoneFrame = new() { Stroke = T.Dim, StrokeThickness = 1.6, StrokeDashArray = [3.4, 3], RadiusX = 23, RadiusY = 23, Margin = new(.8) }; zoneText = Look.Text("Shelf", 13.5, T.Text, semi);
        Grid Zone(string icon, TextBlock text, out Border plate, Rectangle? frame)
        {
            plate = new() { CornerRadius = new(23), Background = Theme.Blue, Opacity = 0 }; var c = Look.Column(new Glyph(icon, 28, T.Text), text.Margin(0, 7)); foreach (FrameworkElement e in c.Children) e.HorizontalAlignment = HorizontalAlignment.Center; c.Middle();
            var g = new Grid { Width = 202.5, Height = 112, Children = { frame ?? (UIElement)new Border { CornerRadius = new(23), Background = T.Fill }, plate, c } }; return g;
        }
        Put("drop", Look.Page(414, 134, Zone("share", Look.Text("Share", 13.5, T.Text, semi), out zoneShare, zoneFrame).At(0, 11), Zone("tray", zoneText, out zoneShelf, null).At(211.5, 11)), 414);
    }

    FrameworkElement[] shelfParts = [];

    void MakeActors()
    {
        FrameworkElement Host(FrameworkElement inner, double size, bool fromLeft = false) => new Canvas { Width = 0, Height = 0, Children = { inner.At(fromLeft ? 0 : -size / 2, -size / 2) } };
        void Add(Part p, FrameworkElement e, double natural) { actors[p] = new(e, natural); body.Children.Add(e); }
        ring = new(Theme); Add(Part.Ring, ring, 19); Add(Part.Tree, new LittleTree(), 24); Add(Part.Load, load, 17); Add(Part.LoadText, new Canvas { Width = 0, Height = 0, Children = { loadText.At(-90, -9, 90) } }, 1);
        smallPhone = new("phone", 14, Theme.Black); smallDot = new() { Width = 22, Height = 22, CornerRadius = new(11), Background = Theme.Green, Child = smallPhone }; smallCall = Look.Text("0:00", 14.5, Theme.Text, FontWeights.SemiBold).Tabular(); smallCall.Middle().Margin(7); Add(Part.Phone, Host(Look.Row(smallDot, smallCall), 22, true), 1);
        smallMicIcon = new("mic", 16, Theme.Text); smallMicPlate = new() { Width = 28, Height = 28, CornerRadius = new(14), Background = Theme.Fill2, Child = smallMicIcon };
        ended = Look.Text("Ended", 13.5, Theme.Text, FontWeights.SemiBold, .8); ended.HorizontalAlignment = HorizontalAlignment.Right; ended.Middle();
        var mute = new Tap(smallMicPlate, 28, 28, 14, null, Brushes.Transparent, "Mute microphone", ToggleMute); smallMic = new Grid { Width = 60, Height = 28, Children = { mute, ended } }; mute.HorizontalAlignment = HorizontalAlignment.Right; Add(Part.Mute, new Canvas { Width = 0, Height = 0, Children = { smallMic.At(-46, -14) } }, 28);
        bars = new(Theme) { IsHitTestVisible = false }; Add(Part.Bars, bars, 20);
        digits = new(Theme) { IsHitTestVisible = false }; digits.Set("0:00", false); Add(Part.Digits, digits, 43);
        cover = new() { Width = 80, Height = 80, CornerRadius = new(17), BorderBrush = new SolidColorBrush(Color.FromArgb(26, 0, 0, 0)), BorderThickness = new(1) }; RenderOptions.SetBitmapScalingMode(cover, BitmapScalingMode.HighQuality);
        cover.MouseLeftButtonUp += (_, e) => { if (moved || state.Open is null or Page.Music) return; e.Handled = true; Turn(Page.Music); }; Add(Part.Art, Host(cover, 80), 80);
        flyer = new() { Width = 48, Height = 48, CornerRadius = new(9), IsHitTestVisible = false, RenderTransformOrigin = new(.5, .5), RenderTransform = new TransformGroup { Children = { flySize, flyPlace } } }; body.Children.Add(flyer.At(Wide / 2 - 24, -24));
        flyX = new(0, v => flyPlace.X = v, .05); flyY = new(240, v => flyPlace.Y = v, .05); flyS = new(2.4, v => flySize.ScaleX = flySize.ScaleY = Math.Max(.01, v)); flyO = new(0, v => { flyer.Opacity = v; flyer.Show(v > .004); }, .004);
    }

    void PlaceRuler(double height) => Canvas.SetTop(ruler, height - 72);

    void ShowViews(Mode mode)
    {
        string? main = mode switch
        {
            Mode.Open => state.Open switch { Page.Music => state.HasTrack ? "player" : "none", Page.Timer => "timer", Page.Shelf => "shelf", Page.Search => "search", _ => "call" },
            Mode.Winding => "timer", Mode.Flash => state.Flash switch { Flash.Level => "level", Flash.Keyboard => "keyboard", Flash.Power => "power", Flash.Year => "year", _ => "word" },
            Mode.Activity => state.Activity switch { Activity.Headphones => "ears", Activity.Claude => "claude", Activity.Hello => "hello", Activity.Midnight => "midnight", _ => "caught" }, Mode.Ringing => "ring", Mode.Lyric => "lyric", Mode.Drop => "drop", _ => null,
        };
        bool head = mode == Mode.Open && state.Flash is Flash.Level or Flash.Keyboard && mode == Mode.Open; string? top = mode != Mode.Open ? null : head ? "head" : "tabs";
        foreach (var (name, v) in views) { bool on = name == main || name == top; if (on && name == "player" && !v.IsOn) board.Follow(media.Position, true); if (on && mode is Mode.Flash or Mode.Lyric && name == main) Canvas.SetTop(v.Root, (layout.H - (mode == Mode.Lyric ? 40 : 36)) / 2); v.Show(on); }
        board.Show(state.HasLyrics); title.IsSeen = main == "player"; weatherRow.Margin = new(!state.HasTrack ? 32 : state.Open == Page.Music ? 130 : 70, 0, 0, 0); searchTab.Show(state.Searches); searchTab.IsQuiet = state.Open != Page.Search;

        bool isCall = state.Call is { IsOver: false }; callTab.Show(isCall); timerTab.Show(state.ShowsTimerTab); shelfTab.Show(prefs.HasShelf); timerTabIcon.Brush = state.Clock != null ? Theme.OrangeInk : Theme.Text;
        callTab.IsQuiet = state.Open != Page.Call; timerTab.IsQuiet = state.Open != Page.Timer; shelfTab.IsQuiet = state.Open != Page.Shelf;
        count.Text = prefs.Shelf.Count.ToString(); countPlate.Show(prefs.Shelf.Count > 0);
        playIcon.Icon = media.IsPlaying ? "pause" : "play"; pinIcon.Icon = prefs.PinsLyrics ? "quote-on" : "quote"; pin.IsQuiet = !prefs.PinsLyrics; pin.Show(state.HasLyrics); ShowHeart(); outIcon.Icon = sound.Output?.IsHeadphones == true ? "ears" : "vol"; scrub.IsEnabled = media.CanSeek;
        if (state.Call is { } c)
        {
            foreach (var (plate, icon) in new[] { (micPlate, micIcon), (smallMicPlate, smallMicIcon) }) { plate.Background = c.IsMuted ? Theme.Red : Theme.Fill2; icon.Icon = c.IsMuted ? "micoff" : "mic"; icon.Brush = c.IsMuted ? Theme.White : Theme.Text; }
            callName.Text = $"{c.App} · {(c.IsOver ? "Ended" : c.IsMuted ? "Nobody hears you" : "Microphone on")}"; smallDot.Background = c.IsOver ? Theme.Text : Theme.Green; smallPhone.Brush = c.IsOver ? Theme.Red : Theme.Black; smallMic.Children[0].Show(!c.IsOver); ended.Show(c.IsOver);
        }
        var k = state.Clock; timerTip.Show(k == null && state.Pull == null); stopwatch.Show(k == null); addMinute.Show(k is { IsUp: false }); pause.Show(k != null); cancel.Show(k != null); pauseIcon.Icon = k?.IsPaused == true ? "play" : "pause"; timerButtons.Opacity = state.Pull != null ? 0 : 1; timerButtons.IsHitTestVisible = state.Pull == null; ruler.TakesPointer = k == null && state.Pull == null;
        zoneShare.Opacity = state.Drop == Zone.Share ? 1 : 0; zoneShelf.Opacity = state.Drop == Zone.Shelf ? 1 : 0; zoneText.Text = prefs.Shelf.Count > 0 ? $"Shelf · {prefs.Shelf.Count}" : "Shelf"; headLevelRow.Show(state.Flash == Flash.Level); headLanguages.Show(state.Flash == Flash.Keyboard);
        ShowRuler();
    }

    void ShowCover()
    {
        cover.Background = media.Cover is { } c ? new ImageBrush(c) { Stretch = Stretch.UniformToFill } : new LinearGradientBrush(Color.FromRgb(255, 122, 143), Color.FromRgb(176, 62, 214), 60);
        cover.Child = media.Cover == null ? new Glyph("note", 44, Theme.White) : null; title.Text = media.Track?.Title ?? ""; artist.Text = media.Track?.Artist ?? "";
    }

    void ShowTime(double at)
    {
        double all = media.Track?.Length ?? 0; passed.Text = TimeText.Of(at); left.Text = all > 0 ? "-" + TimeText.Of(all - Math.Floor(at)) : ""; scrub.Value = all > 0 ? at / all : 0;
    }

    void Roll(double to) { double room = strip.Width - 32, all = tiles.Children.Count * 92 - 4; stripX.To(16 + Math.Clamp(to - 16, Math.Min(0, room - all), 0), Move.Soft); }

    void ShowShelf()
    {
        int n = prefs.Shelf.Count; shelfAll.Text = n == 0 ? "On its way" : n == 1 ? "1 file" : $"All {n} files"; foreach (var e in shelfParts) e.Show(n + loads.Count > 0); shelfBar.Show(n > 0); emptyShelf.Show(n + loads.Count == 0); state.ShelfCount = n; state.HasShelf = prefs.HasShelf;
        var known = tiles.Children.Cast<FrameworkElement>().Where(t => t.Tag is string).ToDictionary(t => (string)t.Tag); tiles.Children.Clear(); foreach (var f in prefs.Shelf) tiles.Children.Add(known.TryGetValue(f, out var t) ? t : Tile(f)); foreach (var l in loads) tiles.Children.Add(LoadTile(l));
        Roll(-9999);
    }

    FrameworkElement Tile(string path)
    {
        var picture = new Image { Width = 56, Height = 56, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality); var name = Look.Text(System.IO.Path.GetFileName(path.TrimEnd('\\')), 12, Theme.Text); name.TextAlignment = TextAlignment.Center;
        var over = new Border { Background = Theme.Fill, CornerRadius = new(14), Opacity = 0 }; var fade = new Live(0, v => over.Opacity = v);
        var remove = new Tap(new Glyph("x", 11, Theme.White), 24, 24, 12, new SolidColorBrush(Color.FromArgb(242, 58, 58, 60)), Theme.Red, "Take off the shelf", () => { prefs.Shelf.Remove(path); ShelfChanged(); }) { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 2, 2, 0), Visibility = Visibility.Hidden };
        var tile = new Grid { Width = 88, Height = 88, Margin = new(0, 0, 4, 0), Tag = path, Background = Brushes.Transparent, ToolTip = null, Children = { over, Look.Column(picture.Margin(0, 6, 0, 3), name.Margin(5, 0, 5)), remove } };
        tile.MouseEnter += (_, _) => { fade.To(1, Move.Still, true); remove.Visibility = Visibility.Visible; }; tile.MouseLeave += (_, _) => { fade.To(0, Move.Still, true); remove.Visibility = Visibility.Hidden; }; DragsFrom(tile, () => [path]); tile.MouseRightButtonUp += (_, e) => { e.Handled = true; TileMenu(path); };
        _ = Task.Run(() => Shell.Picture(path, 112)).ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion) picture.Source = t.Result; }, TaskScheduler.FromCurrentSynchronizationContext()); return tile;
    }
}
