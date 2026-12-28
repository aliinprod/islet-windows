using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Island.App.Services;
using Island.Core;
using Activity = Island.Core.Activity;
using Page = Island.Core.Page;

namespace Island.App.Ui;

/// <summary>New Year, Claude's notes, the weather, the song search and downloads on their way.</summary>
sealed partial class IslandWindow
{
    readonly Garland garland = new();
    readonly WeatherStation weather;
    readonly SongSearch search = new();
    readonly DispatcherTimer season = new(DispatcherPriority.Background), lights = new(DispatcherPriority.Background);
    readonly Delay noteWait = new(), typing = new();
    readonly List<(ClaudeNote Note, uint[] Apps)> notes = [];
    Snow snow = null!; TextBlock bigDigit = null!, newYear = null!, yearWords = null!, noteTitle = null!, noteText = null!, weatherText = null!, searchTip = null!, searchNote = null!, loadText = null!; Glyph noteIcon = null!, weatherIcon = null!; Border notePlate = null!;
    StackPanel weatherRow = null!, shortcuts = null!, finds = null!, happy = null!; TextBox field = null!; Tap searchTab = null!; Spinner load = null!; Live digitPop = null!;
    NewYear? year; DateTime? midnight; int midnightYear; Fireworks? show; bool isAway, rested = true; long glanced = -4_000_000, lit;
    IReadOnlyList<Loading> loads = []; uint[] noteApps = []; nint typedOver; List<Found> found = []; int chosen; CancellationTokenSource? looking;
    public WeatherStation Weather => weather;
    public bool IsCelebrating => midnight != null || show != null;
    public event Action? CelebrationChanged;
#if PROBE
    public static TimeSpan Ahead; public static double? Rest = 0;
    static DateTime Now => DateTime.Now + Ahead; static double IdleFor => Rest ?? Native.Idle;
#else
    static DateTime Now => DateTime.Now; static double IdleFor => Native.Idle;
#endif

    void MakeExtraPages()
    {
        var T = Theme; const double W = IslandLayout.OpenWidth; var semi = FontWeights.SemiBold;
        snow = new(T); body.Children.Insert(3, snow);
        yearWords = Look.Text("", 13.5, T.Text, semi).Tabular(); Put("year", Wing(280, 18, new Canvas { Width = 24, Height = 24, Children = { new LittleTree().At(12, 12.5) } }, yearWords.Margin(9)), 280);

        bigDigit = Look.Text("", 50, T.Text, semi).Tabular(); bigDigit.FontFamily = Look.Display; bigDigit.HorizontalAlignment = HorizontalAlignment.Center; bigDigit.Middle(); bigDigit.RenderTransformOrigin = new(.5, .5); var pop = new ScaleTransform(1, 1); bigDigit.RenderTransform = pop; digitPop = new(1, v => pop.ScaleX = pop.ScaleY = v);
        newYear = Look.Text("", 38, new LinearGradientBrush([new(Color.FromRgb(255, 196, 74), 0), new(Color.FromRgb(255, 110, 96), .36), new(Color.FromRgb(214, 110, 255), .7), new(Color.FromRgb(70, 160, 255), 1)], 0), FontWeights.Bold); newYear.FontFamily = Look.Display; newYear.HorizontalAlignment = HorizontalAlignment.Center;
        var wish = Look.Text("Happy New Year", 13.5, T.Text, semi, .85).Margin(0, -4); wish.HorizontalAlignment = HorizontalAlignment.Center; happy = Look.Column(newYear, wish); happy.Middle(); Put("midnight", new Grid { Width = 296, Height = 90, Children = { bigDigit, happy } }, 296);

        noteIcon = new("ok", 24, Theme.White); notePlate = new() { Width = 40, Height = 40, CornerRadius = new(13), Background = Theme.Blue, Child = noteIcon }; noteTitle = Look.Text("", 16, T.Text, semi); noteText = Look.Text("", 14, T.Text, null, .78);
        Put("claude", Card(notePlate, Look.Column(noteTitle, noteText), 32, new Glyph("go", 20, T.Text) { Opacity = .7 }), 428);
        Put("hello", Card(new Border { Width = 40, Height = 40, CornerRadius = new(13), Background = T.Fill2, Child = new Glyph("island", 24, T.Text) }, Look.Column(Look.Text("Islet lives up here", 16, T.Text, semi), Look.Text("Point at the top of the screen to open it", 14, T.Text, null, .78)), 32), 428);

        field = new() { FontSize = 15, FontFamily = Look.Font, Foreground = T.Text, CaretBrush = T.Text, SelectionBrush = Theme.Blue, Background = Brushes.Transparent, BorderThickness = new(0), Padding = new(0), MaxLength = 120, VerticalContentAlignment = VerticalAlignment.Center, FocusVisualStyle = null };
        field.Template = new ControlTemplate(typeof(TextBox)) { VisualTree = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost") }; System.Windows.Automation.AutomationProperties.SetName(field, "Search Yandex Music");
        searchTip = Look.Text("Song or artist", 15, T.Text, null, .6); searchTip.Middle(); searchNote = Look.Text("", 14, T.Text, null, .78); searchNote.TextAlignment = TextAlignment.Center; finds = new() { Width = W - 40 }; field.TextChanged += (_, _) => Typed(); field.Middle();
        var box = new Border { Width = W - 52, Height = 40, CornerRadius = new(20), Background = T.Fill, Child = new Grid { Margin = new(13, 0, 16, 0), Children = { new Glyph("search", 18, T.Text) { HorizontalAlignment = HorizontalAlignment.Left, Opacity = .8 }, new Grid { Margin = new(29, 0, 0, 1), Children = { searchTip, field } } } } };
        box.MouseLeftButtonDown += (_, e) => { e.Handled = true; field.Focus(); };
        Tap Shortcut(string icon, Found f)
        {
            Tap t = null!; var spot = new Grid { Width = 17, Height = 17, Children = { new Glyph(icon, 17, T.Text) } };
            t = new(Look.Row(spot.Middle(), Look.Text(f.Title, 14, T.Text, semi).Margin(8, 0, 0, 1).Middle()), (W - 60) / 2, 36, 18, T.Fill, T.Fill, $"Play {f.Title}", () => Play(f)) { Tag = (f, spot), Deep = .97 }; return t;
        }
        shortcuts = Look.Row(Shortcut("heart", Found.Favorites).Margin(0, 0, 8, 0), Shortcut("vibe", Found.Vibe));
        Put("search", Look.Page(W, 284, box.At(26, 44), searchNote.At(26, 105, W - 52), finds.At(20, 92), shortcuts.At(26, 97)), W);
        PreviewKeyDown += SearchKey; Deactivated += (_, _) => { if (state.Open == Page.Search) { typedOver = 0; Close(); } };

        load = new(T, 7); loadText = Look.Text("", 13, T.Text, semi, .9).Tabular(); loadText.TextAlignment = TextAlignment.Right; loadText.Middle();
        weatherIcon = new("cloud", 18, T.Text); weatherText = Look.Text("", 13, T.Text, semi).Tabular(); weatherRow = Look.Row(weatherIcon.Middle(), weatherText.Margin(6, 0, 0, 1).Middle()); weatherRow.HorizontalAlignment = HorizontalAlignment.Left; weatherRow.IsHitTestVisible = false;
    }

    void BeginExtras()
    {
        season.Tick += (_, _) => Season(); lights.Tick += (_, _) => { long now = Environment.TickCount64; double d = lit == 0 ? 0 : Math.Min(.2, (now - lit) / 1000.0); lit = now; garland.Twinkle(d, true); if (snow.IsShown) snow.Fall(d, w.X, h.X); }; weather.Changed += ShowWeather; ShowWeather();
        if (prefs.IsNew) { var d = new Delay(); d.Set(1400, () => { Show(Activity.Hello, 8000); SaveAsked?.Invoke(); }); rested = false; glanced = Environment.TickCount64; }
        var first = new Delay(); first.Set(2500, Season);
    }

    // New Year

    void Season()
    {
        season.Stop(); var now = Now; year = prefs.ShowsNewYear ? NewYear.At(now) : null; double idle = IdleFor, left = year is { HasBegun: false } y ? y.Left.TotalSeconds : double.MaxValue;
        bool counts = year is { IsLastHour: true }; if (counts != state.CountsYear) { state.CountsYear = counts; if (!counts) digits.Set(Face(), false); Render(Move.Open); }
        if (midnight == null && show == null && !isFull && !isAway)
        {
            if (left <= 10.6) Celebrate(year!.Midnight, year.Year);
            else if (year?.IsWorthCelebrating(prefs.Celebrated) == true && idle < 5 && IsFree) Celebrate(now.AddSeconds(3.3), year.Year);
        }
        if (isAway || idle > 300) rested = true; else if (rested && idle < 5 && IsFree && midnight == null && year is { IsLastHour: false } && Environment.TickCount64 - glanced > 3_600_000) { rested = false; glanced = Environment.TickCount64; yearWords.Text = year.Words; Show(Flash.Year, 6000); }
        PaceLights(); season.Interval = TimeSpan.FromSeconds(left < 130 ? .2 : 5); season.Start();
    }

    bool IsFree => !isFull && !isAway && state is { Open: null, Ringing: null, Activity: null, Flash: null, Drop: null, Pull: null };

    void PaceLights()
    {
        bool on = year != null && !isFull && !isClosing && state.Mode != Mode.Thin, open = state.Mode == Mode.Open, lively = on && !Motion.IsReduced && !isAway && IdleFor < 120; garland.Show(on); snow.Show(on && open && !Motion.IsReduced);
        if (!lively) { if (lights.IsEnabled) { lights.Stop(); lit = 0; garland.Twinkle(0, false); } return; }
        double ms = open ? 33 : 80; if (lights.Interval.TotalMilliseconds != ms) lights.Interval = TimeSpan.FromMilliseconds(ms); if (!lights.IsEnabled) { lit = 0; lights.Start(); }
    }

    public void ToggleCelebration() { if (IsCelebrating) StopCelebration(); else Celebrate(Now.AddSeconds(3.4), NewYear.At(Now)?.Year ?? Now.Year + 1); }

    void Celebrate(DateTime at, int number)
    {
        midnight = at; midnightYear = number; newYear.Text = number.ToString(CultureInfo.InvariantCulture); bigDigit.Text = ""; CountDown(); double left = (at - Now).TotalSeconds; Show(Activity.Midnight, (left + 9) * 1000);
        if (!Motion.IsReduced)
        {
            var letters = Spelled(number); var (sw, sh) = (screen.Width, screen.Height); var (x, y) = (screen.Left, screen.Top); long asked = Stopwatch.GetTimestamp();
            _ = Task.Run(() => new Fireworks(sw, sh, letters, Environment.TickCount)).ContinueWith(t => { if (midnight == null || t.Status != TaskStatus.RanToCompletion) return; show = t.Result; show.Ended += () => Dispatcher.BeginInvoke(() => { show = null; CelebrationChanged?.Invoke(); }); show.Start(x, y, handle, left - Stopwatch.GetElapsedTime(asked).TotalSeconds); }, TaskScheduler.FromCurrentSynchronizationContext());
        }
        CelebrationChanged?.Invoke();
    }

    readonly Delay second = new();
    void CountDown()
    {
        if (midnight is not { } at) return; double left = (at - Now).TotalSeconds; bool isOver = left <= .004; happy.Show(isOver); bigDigit.Show(!isOver);
        if (isOver) { digitPop.Jump(1); if (year?.Year == midnightYear && NewYear.At(Now) is { HasBegun: true } && prefs.Celebrated != midnightYear) { prefs.Celebrated = midnightYear; SaveAsked?.Invoke(); } second.Set(8800, () => { midnight = null; CelebrationChanged?.Invoke(); }); return; }
        var n = Math.Ceiling(left - .004).ToString("0", CultureInfo.InvariantCulture); if (n != bigDigit.Text) { bigDigit.Text = n; digitPop.Jump(1.35); digitPop.To(1, Move.Flash); } second.Set(Math.Max(8, (left - Math.Floor(left - .004)) * 1000 + 4), CountDown);
    }

    void StopCelebration() { show?.Stop(); second.Clear(); midnight = null; if (state.Activity == Activity.Midnight) { state.Activity = null; activity.Clear(); Render(Move.Close); } CelebrationChanged?.Invoke(); }

    static List<(double, double)> Spelled(int number)
    {
        var g = new FormattedText(number.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Look.Display, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 100, Brushes.White, 1).BuildGeometry(default); var b = g.Bounds; var all = new List<(double, double)>(); const double step = .052;
        for (double y = step / 2; y < 1; y += step) for (double x = step / 2; x < b.Width / b.Height; x += step) if (g.FillContains(new Point(b.X + x * b.Height, b.Y + y * b.Height))) all.Add((x - b.Width / b.Height / 2, y - .5)); return all;
    }

    public void Locked(bool locked) { isAway = locked; Season(); if (!locked) NextNote(); }

    // Claude

    public void ClaudeSaid(ClaudeNote note, uint[] apps)
    {
        if (!isAway && IdleFor < 90 && ClaudeLine.IsInFront(apps)) return; notes.RemoveAll(n => n.Note.Session == note.Session); notes.Add((note, apps)); if (notes.Count > 4) notes.RemoveAt(0); NextNote();
    }

    void NextNote()
    {
        noteWait.Clear(); if (notes.Count == 0) return; if (!IsFree || IdleFor > 90 || midnight != null) { noteWait.Set(1000, NextNote); return; }
        var (note, apps) = notes[0]; notes.RemoveAt(0); if (ClaudeLine.IsInFront(apps)) { NextNote(); return; }
        noteApps = apps; noteTitle.Text = note.NeedsYou ? "Claude needs you" : "Claude is done"; noteText.Text = note.Project ?? "Claude Code"; noteIcon.Icon = note.NeedsYou ? "quote" : "ok"; noteIcon.Brush = note.NeedsYou ? Theme.Black : Theme.White; notePlate.Background = note.NeedsYou ? Theme.Orange : Theme.Blue;
        Show(Activity.Claude, note.NeedsYou ? 12000 : 6000); noteWait.Set(1500, NextNote);
    }

    // Weather

    void ShowWeather()
    {
        weatherRow.Show(prefs.ShowsWeather && weather.Now != null); if (weather.Now is not { } now) return; weatherText.Text = $"{now.Text(WeatherStation.IsFahrenheit)}  {weather.Where}";
        weatherIcon.Icon = now.Sky switch { Sky.Clear => now.IsDay ? "sun" : "moon", Sky.Partly => now.IsDay ? "partly" : "cloud", Sky.Fog => "fog", Sky.Rain => "rain", Sky.Snow => "snow", Sky.Storm => "storm", _ => "cloud" };
    }

    // Search

    void StartTyping() { if (IsActive) { field.Focus(); return; } var front = Native.GetForegroundWindow(); typedOver = front == handle ? 0 : front; Native.SetForegroundWindow(handle); Activate(); field.Focus(); Keyboard.Focus(field); }
    void EndTyping()
    {
        looking?.Cancel(); typing.Clear(); if (field.Text.Length > 0) field.Text = ""; if (IsActive && typedOver != 0) Native.SetForegroundWindow(typedOver); typedOver = 0;
    }

    void Typed()
    {
        isHasty = false; searchTip.Show(field.Text.Length == 0); looking?.Cancel(); var words = field.Text.Trim(); if (words.Length == 0) { typing.Clear(); answered = ""; ShowFinds([], ""); return; }
        typing.Set(240, async () => { var mine = looking = new(); var all = await search.Look(words, mine.Token); if (mine.IsCancellationRequested) return; answered = words; ShowFinds(all ?? [], all == null ? "Can't reach Yandex Music" : all.Count == 0 ? "Nothing found" : ""); if (isHasty && found.Count > 0) Play(found[0]); isHasty = false; });
    }

    /// <summary>What the rows on the page are the answer to. Enter before the answer to newer words plays the first one as soon as it's there.</summary>
    string answered = ""; bool isHasty;
    void PlayChosen()
    {
        if (field.Text.Trim() != answered) isHasty = true; else if (chosen < found.Count) Play(found[chosen]);
        else if (shortcuts.IsVisible && shortcuts.Children.OfType<Tap>().FirstOrDefault(t => t.IsChosen) is { } t) Play((((Found, Grid))t.Tag).Item1);
    }
    void ChooseShortcut(int n) { for (int i = 0; i < shortcuts.Children.Count; i++) ((Tap)shortcuts.Children[i]).IsChosen = i == n; }

    void ShowFinds(List<Found> all, string note)
    {
        found = all; chosen = 0; ChooseShortcut(-1); searchNote.Text = note; searchNote.Show(all.Count == 0 && note != ""); shortcuts.Show(all.Count == 0 && note == ""); finds.Children.Clear(); var end = looking?.Token ?? default;
        foreach (var f in all)
        {
            var picture = new Border { Width = 32, Height = 32, CornerRadius = new(f.IsArtist ? 16 : 7), Background = Theme.Fill2, Child = new Glyph("note", 17, Theme.Text) { Opacity = .6 } }; var words = Look.Column(Look.Text(f.Title, 14, Theme.Text, FontWeights.SemiBold), Look.Text(f.Detail, 12.5, Theme.Text, null, .78)); words.Width = 316;
            var plate = new Border { CornerRadius = new(12), Background = Theme.Fill, Opacity = 0 }; var row = new Grid { Width = 450, Height = IslandLayout.RowHeight, Children = { plate, Look.Row(picture.Margin(10).Middle(), words.Margin(12).Middle()), new Glyph("play", 15, Theme.Text) { HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 0, 14, 0), Opacity = .75 } } };
            var tap = new Tap(row, 450, IslandLayout.RowHeight, 12, null, Brushes.Transparent, $"Play {f.Title}, {f.Detail}", () => Play(f)) { Deep = .98 }; int n = finds.Children.Count; tap.MouseEnter += (_, _) => Choose(n); finds.Children.Add(tap);
            if (f.Cover is { } at) _ = Cover(at, picture, end);
        }
        Choose(0); if (state.FoundRows != all.Count) { state.FoundRows = all.Count; if (state.Open == Page.Search) Render(Move.Open); }
    }
    async Task Cover(string at, Border into, CancellationToken end) { if (await search.Cover(at, end) is { } b) { into.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; into.Child = null; } }
    void Choose(int n) { chosen = n; for (int i = 0; i < finds.Children.Count; i++) { var row = (Grid)((Tap)finds.Children[i]).Content; row.Children[0].Opacity = i == n ? 1 : 0; row.Children[2].Visibility = i == n ? Visibility.Visible : Visibility.Hidden; } }

    Found? coming;
    async void Play(Found f)
    {
#if PROBE
        if (Motion.Without.Contains("player")) { Console.WriteLine($"would play {f.Title} / {f.Detail}"); return; }
#endif
        if (coming != null) return; var before = media.Track; if (media.IsPlaying && !f.IsArtist && before != null && before.Title == f.Title && f.Detail.StartsWith(before.Artist.Split(',')[0], StringComparison.OrdinalIgnoreCase)) { Turn(Page.Music); return; }
        coming = f; int n = found.IndexOf(f); Wait(n, true); bool played = media.IsPlaying;
        bool Heard() => media.IsPlaying && media.Track is { } t && (!played || t.Title != before?.Title || t.Artist != before.Artist);
        bool plays = await YandexPlayer.Play(f, handle, () => Dispatcher.Invoke(Heard)); coming = null; Wait(n, false);
        if (!plays) { if (state.Open == Page.Search) Close(); Word("x", "Yandex Music didn't play it"); }
        else if (state.Open == Page.Search) { Turn(Page.Music); heldUntil = Environment.TickCount64 + 2500; }
    }

    // The heart. Yandex Music alone knows what's liked, so it's asked once the island has been open for a moment.

    Tap heart = null!; Glyph heartIcon = null!; readonly Delay asksHeart = new();
    string? heartOf; bool? liked; long heartAt; bool heartWaits; int heartTurn;
    string? Hearted => media.Track is { App: YandexPlayer.App } t ? $"{t.Title}\n{t.Artist}" : null;

    void ShowHeart()
    {
        var of = Hearted; if (of != heartOf) { heartOf = of; liked = null; heartAt = 0; }
        heart.Show(of != null); heartIcon.Icon = liked == true ? "heart" : "heart-off"; heartIcon.Brush = liked == true ? Theme.Red : Theme.Text; heart.IsQuiet = liked != true;
        if (of == null || state.Open != Page.Music) { asksHeart.Clear(); heartWaits = false; }
        else if (!heartWaits && (heartAt == 0 || Environment.TickCount64 > heartAt)) { heartWaits = true; asksHeart.Set(650, () => { heartWaits = false; AskHeart(null); }); }
    }

    async void AskHeart(bool? wanted)
    {
        var of = heartOf; if (of == null) return; int turn = ++heartTurn; heartAt = Environment.TickCount64 + 30000; var now = await YandexPlayer.Like(wanted, handle); if (of != heartOf || turn != heartTurn || wanted == null && now == null) return;
        if (wanted != null && now != wanted) Word("x", "Yandex Music didn't change it"); liked = now ?? !wanted; heartAt = Environment.TickCount64 + 300000; ShowHeart();
    }

    void Like() { if (heartOf == null) return; asksHeart.Clear(); heartWaits = false; bool want = liked != true; liked = want; AskHeart(want); ShowHeart(); }

    void Wait(int n, bool waits)
    {
        foreach (var s in shortcuts.Children.OfType<Tap>())
        {
            var (f, spot) = ((Found, Grid))s.Tag; if (spot.Children.Count > 1) spot.Children.RemoveAt(1); bool mine = waits && f == coming; spot.Children[0].Visibility = mine ? Visibility.Hidden : Visibility.Visible;
            if (mine) spot.Children.Add(new Canvas { Width = 0, Height = 0, HorizontalAlignment = HorizontalAlignment.Center, Children = { new Spinner(Theme, 7) { Runs = true } } });
        }
        if (n < 0 || n >= finds.Children.Count) return; var row = (Grid)((Tap)finds.Children[n]).Content; if (row.Children.Count > 3) row.Children.RemoveAt(3); ((Glyph)row.Children[2]).Opacity = waits ? 0 : .75;
        if (waits) row.Children.Add(new Canvas { Width = 0, Height = 0, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 0, 24, 0), Children = { new Spinner(Theme, 7) { Runs = true } } });
    }

    void SearchKey(object sender, KeyEventArgs e)
    {
        if (state.Open != Page.Search) return;
        if (field.Text.Length == 0 && shortcuts.IsVisible && e.Key is (Key.Down or Key.Left or Key.Right or Key.Up)) ChooseShortcut(e.Key switch { Key.Up => -1, Key.Right => 1, Key.Left => 0, _ => Math.Max(0, shortcuts.Children.OfType<Tap>().ToList().FindIndex(t => t.IsChosen)) });
        else if (e.Key == Key.Escape) Close(); else if (e.Key == Key.Down && chosen < found.Count - 1) Choose(chosen + 1); else if (e.Key == Key.Up && chosen > 0) Choose(chosen - 1); else if (e.Key == Key.Enter) PlayChosen(); else return; e.Handled = true;
    }

    // Downloads on their way

    public void Loads(IReadOnlyList<Loading> now)
    {
        bool same = now.Count == loads.Count; loads = now; loadText.Text = now.Count == 0 ? loadText.Text : CaughtFiles.Size(now.Sum(l => l.Bytes)); load.Runs = now.Count > 0; state.IsLoading = now.Count > 0;
        if (!same) { ShowShelf(); Render(Move.Open); } else foreach (var t in tiles.Children.OfType<Grid>().Where(t => t.Tag is Loading)) { var l = now.FirstOrDefault(l => l.Path == ((Loading)t.Tag).Path); if (l != null) ((TextBlock)t.Children[1]).Text = CaughtFiles.Size(l.Bytes); }
    }

    FrameworkElement LoadTile(Loading l)
    {
        var ring = new Spinner(Theme, 13) { Runs = true }; var name = Look.Text(l.Name ?? "Download", 12, Theme.Text); name.TextAlignment = TextAlignment.Center; name.VerticalAlignment = VerticalAlignment.Bottom; name.Margin = new(5, 0, 5, 5);
        var size = Look.Text(CaughtFiles.Size(l.Bytes), 11, Theme.Text, FontWeights.SemiBold, .8).Tabular(); size.HorizontalAlignment = HorizontalAlignment.Center; size.VerticalAlignment = VerticalAlignment.Top; size.Margin = new(0, 48, 0, 0);
        return new Grid { Width = 88, Height = 88, Margin = new(0, 0, 4, 0), Tag = l, Children = { new Canvas { Width = 0, Height = 0, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 26, 0, 0), Children = { ring } }, size, name } };
    }

    void TileMenu(string path)
    {
        void Run(string file, string? args) { Close(); try { Process.Start(args == null ? new ProcessStartInfo(file) { UseShellExecute = true } : new ProcessStartInfo(file, args))?.Dispose(); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException) { Word("x", "Windows couldn't open this"); } }
        Pop([new("Open", null, () => Run(path, null)), new("Show in folder", null, () => Run("explorer.exe", $"/select,\"{path}\"")), new("Share", null, () => Share([path])), new("Take off the shelf", null, () => { prefs.Shelf.Remove(path); ShelfChanged(); })], lastX, lastY + 4, false);
    }

    void HideCall() { if (state.Call is not { IsOver: false } c) return; if (c.IsMuted) sound.MuteMicrophone(false); state.Call = null; if (state.Open == Page.Call) state.Open = Page.Music; Render(Move.Close); }
}
