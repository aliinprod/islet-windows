using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Island.App.Services;
using Island.Core;

namespace Island.App.Ui;

sealed partial class IslandWindow
{
    readonly Delay hover = new(), flashes = new(), activity = new(), tired = new(), dropGone = new();
    readonly DispatcherTimer beat = new(DispatcherPriority.Render);
    readonly DispatcherTimer swing = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(130) };
    long lastBeat, heldUntil, rangAt;
    int swings;
    double lastX, lastY;
    bool isIn, onMute, isWarm, moved, dragsOut, pressed, near, waitsForDrop;
    Px latest; bool latestDrags, posted;
    Point pressedAt;
    int? pointed;
    string? sung;
    SoundPlayer? alarm;

    void Begin()
    {
        watcher.IsNear = p => Math.Abs(p.X - (screen.Left + screen.Width / 2)) < 480 * scale && p.Y >= screen.Top && p.Y - screen.Top < 460 * scale;
        watcher.Moved += (p, drags) => { latest = p; latestDrags = drags; if (posted) return; posted = true; Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { posted = false; Pointer((latest.X - screen.Left - screen.Width / 2.0) / scale, (latest.Y - screen.Top) / scale, latestDrags); }); };
        beat.Tick += (_, _) => Beat(); swing.Tick += (_, _) => Swing(); media.Changed += TrackChanged; media.CoverChanged += ShowCover; media.Moved += () => { if (state.Open == Page.Music && !scrub.IsDragging) { ShowTime(media.Position); board.Follow(media.Position); } };
        root.MouseLeftButtonDown += Press; root.MouseMove += Drag; root.MouseLeftButtonUp += Release; root.LostMouseCapture += (_, _) => { if (state.Pull != null) EndPull(); pressed = false; };
        root.MouseRightButtonUp += (_, e) => { e.Handled = true; hover.Clear(); ShowMenu(); };
        DragOver += Over; DragEnter += Over; DragLeave += (_, _) => { if (state.Drop is Zone.Share or Zone.Shelf) { state.Drop = Zone.None; Render(Move.Flash); } }; Drop += Take;
        prefs.Shelf.RemoveAll(f => !Exists(f)); ApplyPrefs(); ShowCover(); ShowShelf(); state.Open = null; state.Clock = Countdown.Resume(prefs.Clock, DateTime.UtcNow); keepsClock = true; Render(Move.Open); TrackChanged(); BeginExtras();
    }

    bool keepsClock;
    void KeepClock()
    {
        if (!keepsClock) return; var now = DateTime.UtcNow; var kept = state.Clock?.Keep(now); if (kept == null ? prefs.Clock == null : kept.IsAsGoodAs(prefs.Clock, now)) return;
        prefs.Clock = kept; SaveAsked?.Invoke();
    }

    static bool Exists(string f) => File.Exists(f) || Directory.Exists(f);

    public void ApplyPrefs()
    {
        if (handle != 0 && zoom != prefs.Zoom) Place();
        state.PinsLyrics = prefs.PinsLyrics; state.WindsClock = prefs.WindsClock; state.HasShelf = prefs.HasShelf; watcher.ReadsKeyboard = prefs.ShowsKeyboard; media.Only = prefs.Player;
        state.Searches = prefs.SearchesSongs && SongSearch.IsThere; weather.Set(prefs.ShowsWeather, prefs.City); ShowWeather(); if (!prefs.ShowsNewYear && IsCelebrating) StopCelebration(); if (season.IsEnabled) Season(); if (state.Open == Page.Search && !state.Searches) state.Open = Page.Music;
        nothing.Text = prefs.Player == null ? "Play something in any app" : $"Play something in {Shell.App(prefs.Player).Name}";
        if (!prefs.ShowsCalls && state.Call != null) { if (state.Call.IsMuted) sound.MuteMicrophone(false); state.Call = null; }
        if (state.Open == Page.Shelf && !prefs.HasShelf || state.Open == Page.Timer && !state.ShowsTimerTab || state.Open == Page.Call && state.Call == null) state.Open = Page.Music; if (layout != null) Render(Move.Open);
    }

    void TrackChanged()
    {
        bool had = state.HasTrack, played = state.IsPlaying; state.HasTrack = media.Track != null; state.IsPlaying = media.IsPlaying;
        if (state.IsPlaying) { state.IsTired = false; tired.Clear(); }
        else if (state.HasTrack && !had) state.IsTired = true;
        else if (played) tired.Set(12000, () => { state.IsTired = true; Render(Move.Close); });
        ShowTime(media.Position); title.Text = media.Track?.Title ?? ""; artist.Text = media.Track?.Artist ?? "";
        var key = media.Track is { } t ? $"{t.Title}\n{t.Artist}\n{t.Length:0}" : null;
        if (key != sung) { sung = key; Sing(null); if (media.Track is { } now) _ = FindLyrics(now, key!); }
        Render(state.HasTrack && !had ? Move.Open : Move.Close);
    }

    void Sing(LyricSheet? sheet) { double length = media.Track?.Length ?? 0; board.Load(sheet, length); ticker.Load(sheet, length); state.HasLyrics = sheet != null; }

    async Task FindLyrics(Track track, string key)
    {
#if PROBE
        if (Sheet != null) { Sing(Sheet); return; }
#endif
        foreach (int wait in LyricWaits)
        {
            if (wait > 0) await Task.Delay(wait * 1000); if (key != sung) return; var (answered, sheet) = await finder.Find(track); if (key != sung) return; if (!answered) continue;
            Sing(sheet); if (sheet != null) { board.Follow(media.Position, true); Render(Move.Open); } return;
        }
    }
    /// <summary>Without an answer the lyrics are asked for again after so many seconds, as long as the song goes on.</summary>
    static readonly int[] LyricWaits = [0, 4, 15, 45, 90];
#if PROBE
    public LyricSheet? Sheet;
#endif

    void Pace()
    {
        bool seen = !isFull && !isClosing, music = state.IsPlaying && state.HasTrack && seen; var mode = state.Mode;
        bool year = state.CountsYear && state.Clock == null && mode == Mode.Compact && seen;
        double ms = music && mode is Mode.Open or Mode.Lyric && state.HasLyrics && seen || music && mode is Mode.Compact ? 33 : state.Clock is { IsUp: true, IsPaused: false } && state.Open == Page.Timer ? 50 : state.Clock is { IsPaused: false } ? 100 : music && mode == Mode.Open ? 33 : state.Call is { IsOver: false } || year ? 250 : !bars.IsLow && state.HasTrack && seen ? 33 : 0;
        if (ms == 0) { beat.Stop(); lastBeat = 0; return; }
        if (!beat.IsEnabled) { lastBeat = Environment.TickCount64; beat.Interval = TimeSpan.FromMilliseconds(ms); beat.Start(); } else if (beat.Interval.TotalMilliseconds != ms) beat.Interval = TimeSpan.FromMilliseconds(ms);
    }

    void Beat()
    {
        long now = Environment.TickCount64; double d = lastBeat == 0 ? 0 : (now - lastBeat) / 1000.0; lastBeat = now; var mode = state.Mode; bool seen = !isFull;
        if (state.HasTrack && seen && mode is Mode.Compact or Mode.Lyric or Mode.Open)
        {
            bars.Beat(now / 1000.0, d, state.IsPlaying); double at = media.Position; if (mode == Mode.Open && state.Open == Page.Music && !scrub.IsDragging) { ShowTime(at); board.Follow(at); } if (mode == Mode.Lyric) ticker.Follow(at);
        }
        if (state.Call is { } c) { if (!c.IsOver) c.Seconds += d; callTime.Text = smallCall.Text = TimeText.Of(c.Seconds); }
        if (state.Clock is { } k)
        {
            if (k.Advance(d)) { RingNow(k.Total); return; }
            ring.Left = k.IsUp ? .25 : k.Left; if (digits.Set(Face(), !k.IsUp) && state.Pull == null) Render(Move.Open); if (state.Open == Page.Timer) ShowRuler();
        }
        else if (state.CountsYear && mode == Mode.Compact && digits.Set(Face(), true)) Render(Move.Open);
        if (state.HasTrack && !state.IsPlaying && bars.IsLow) Pace();
    }

    string Face()
    {
        if (state is { CountsYear: true, Clock: null, Pull: null } && state.Open != Page.Timer) return TimeText.Of(Math.Max(0, Math.Ceiling((NewYear.At(Now)?.Left ?? default).TotalSeconds)));
        if (state.Pull != null || state.Clock == null) { int? s = state.Pull != null ? state.Pull.Stop : pointed; return TimeText.Of(s is > 0 ? TimerStops.Minutes[s.Value - 1] * 60 : 0); }
        var c = state.Clock; return TimeText.Of(c.IsUp ? c.Seconds : Math.Ceiling(c.Seconds), c.IsUp && state.Open == Page.Timer);
    }

    void ShowRuler()
    {
        var c = state.Pull == null ? state.Clock : null; int? s = state.Pull != null ? state.Pull.Stop : pointed;
        if (c != null) ruler.Set(c.IsUp ? 0 : TimerStops.Position(c.Seconds / 60), c.IsUp || c.IsPaused ? "" : "Ends at " + DateTime.Now.AddSeconds(c.Seconds).ToString("HH:mm"), true);
        else ruler.Set(s ?? 0, s is { } n ? TimerStops.Label(n) : state.Pull != null ? "Keep pulling" : "", false);
        digits.Opacity = c == null && s == null && (state.Open == Page.Timer || state.Pull != null) ? .5 : 1;
    }

    void Point(int? stop) { if (state.Clock != null || pointed == stop || stop == null && !ruler.IsMouseOver && state.Open != Page.Timer) return; pointed = stop; digits.Set(Face(), false); ShowRuler(); }

    void RingNow(double total)
    {
        state.Clock = null; state.Open = null; state.Flash = null; state.Activity = null; state.Ringing = total; ringText.Text = TimerStops.Label(Math.Max(1, Array.IndexOf(TimerStops.Minutes, (int)Math.Round(total / 60)) + 1)) + " timer"; Render(Move.Open); rangAt = Environment.TickCount64; swings = 0; swing.Start();
        var file = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Alarm01.wav");
        try { if (File.Exists(file)) { alarm = new(file); alarm.PlayLooping(); } else SystemSounds.Exclamation.Play(); } catch (Exception e) when (e is InvalidOperationException or IOException) { }
    }

    void Swing() { if (state.Ringing == null || Environment.TickCount64 - rangAt > 60000) { swing.Stop(); bellTurn.To(0, Move.Fade); alarm?.Stop(); return; } double[] turns = [20, -17, 12, -8, 4, 0, 0, 0, 0, 0, 0, 0]; bellTurn.To(Motion.IsReduced ? 0 : turns[swings++ % turns.Length], Move.Flash); }
    void Quiet() { state.Ringing = null; alarm?.Stop(); alarm = null; Render(Move.Close); }
    void AddMinute() { if (state.Ringing != null) { Quiet(); state.Clock = Countdown.Minutes(1); } else state.Clock?.AddMinute(); Render(Move.Open); }
    void TogglePause() { if (state.Clock is { } c) c.IsPaused = !c.IsPaused; Render(Move.Flash); }
    void TogglePlay() => media.Toggle();
    void SeekTo(double s) { media.Seek(s); board.Rest(); board.Follow(s); ShowTime(s); }

    void StartAt(int stop)
    {
        state.Clock = stop == 0 ? Countdown.Stopwatch() : Countdown.Minutes(TimerStops.Minutes[stop - 1]); pointed = null; state.Pull = null; state.Activity = null; state.Flash = null; if (state.Ringing != null) Quiet(); heldUntil = Environment.TickCount64 + 1600; state.Open = Page.Timer; Render(Move.Open); Settle();
    }

    void OpenUp(Page? page = null) { hover.Clear(); flashes.Clear(); activity.Clear(); state.Open = page ?? state.FirstPage(lastX > 0); state.Flash = null; state.Activity = null; state.IsPeeking = false; pointed = null; Render(Move.Open); }
    public new void Close() { bool typed = state.Open == Page.Search; heldUntil = 0; state.Open = null; pointed = null; state.IsPeeking = false; board.Rest(); Render(Move.Close); if (typed) EndTyping(); }
    void Turn(Page page)
    {
        bool typed = state.Open == Page.Search; pointed = null; state.Open = state.Open == page && page != Page.Music ? Page.Music : page; if (state.Open == Page.Search) { if (finds.Children.Count == 0) Typed(); } Render(Move.Open); if (state.Open == Page.Search) StartTyping(); else if (typed) EndTyping();
    }

    void Settle()
    {
        hover.Clear(); if (scrub.IsDragging || state.Pull != null || state.Drop != null || dragsOut || menu != null || isFull) return;
        if (isIn)
        {
            if (state.Open != null) return; if (state.Mode is Mode.Ringing || state.Activity is Activity.Caught or Activity.Claude) { activity.Clear(); return; } if (state.Activity == Activity.Midnight) return;
            if (onMute) { if (state.IsPeeking) { state.IsPeeking = false; Render(Move.Close); } return; }
            if (!state.IsPeeking) { state.IsPeeking = true; Render(Move.Peek); } hover.Set(state.IsMaximized ? 220 : 100, () => OpenUp());
        }
        else if (state.Open == Page.Search && IsActive) return;
        else if (state.Open != null) hover.Set(Math.Max(180, heldUntil - Environment.TickCount64), Close);
        else { if (state.IsPeeking) { state.IsPeeking = false; Render(Move.Close); } if (state.Activity is Activity.Caught or Activity.Claude) EndActivity(1500); }
    }

    void Pointer(double x, double y, bool drags)
    {
        lastX = x; lastY = y; if (isFull || isClosing) return;
        bool warm = Math.Abs(x) < 330 && y < 200; if (warm != isWarm) { isWarm = warm; SeeGlass(warm); } Motion.GetReady();
        bool inShape = Inside(x, y); LetThrough(!inShape && state.Pull == null && !scrub.IsDragging && Math.Abs(x) <= Wide / 2 && y <= Tall && !Inside(x, y, state.Drop != null ? 30 : 0));
        if (drags && !dragsOut && prefs.TakesFiles) { EndDropWait(); DragNear(x, y); return; }
        if (state.Drop != null || near)
        {
            if (!waitsForDrop) { waitsForDrop = true; dropGone.Set(state.Drop != null ? 350 : 60, () => { waitsForDrop = near = false; state.Drop = null; state.IsPeeking = false; Render(Move.Close); Settle(); }); }
            return;
        }
        if (pressed || scrub.IsDragging || dragsOut) return;
        bool now = Inside(x, y, state.Open != null ? 12 : state.Mode == Mode.Thin && !state.IsMaximized ? 18 : 0), mute = now && state.Open == null && state.Call is { IsOver: false } && x > w.X / 2 - 48;
        if (now == isIn && mute == onMute) return; isIn = now; onMute = mute; Settle();
    }

    void EndDropWait() { waitsForDrop = false; dropGone.Clear(); }

    void DragNear(double x, double y)
    {
        double d = Math.Sqrt(Math.Pow(Math.Max(0, Math.Abs(x) - w.X / 2), 2) + Math.Pow(Math.Max(0, y - h.X), 2));
        if (state.Drop == null) { if (d < 56) { hover.Clear(); state.Open = null; state.Drop = Zone.None; state.IsPeeking = false; near = true; Render(Move.Open); } else if (d < 190 != near) { near = state.IsPeeking = d < 190; Render(Move.Peek); } }
        else if (d > 96) { state.Drop = null; near = state.IsPeeking = false; Render(Move.Close); }
    }

    void Over(object sender, DragEventArgs e)
    {
        e.Handled = true; e.Effects = DragDropEffects.None; if (dragsOut || !prefs.TakesFiles || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        double x = e.GetPosition(root).X - Wide / 2; var zone = x < 0 ? Zone.Share : Zone.Shelf; e.Effects = e.AllowedEffects.HasFlag(DragDropEffects.Link) ? DragDropEffects.Link : e.AllowedEffects.HasFlag(DragDropEffects.Copy) ? DragDropEffects.Copy : DragDropEffects.Move;
        EndDropWait(); if (state.Drop == zone) return; hover.Clear(); state.Open = null; state.IsPeeking = false; state.Drop = zone; near = true; Render(Move.Flash);
    }

    void Take(object sender, DragEventArgs e)
    {
        e.Handled = true; EndDropWait(); var zone = e.GetPosition(root).X < Wide / 2 ? Zone.Share : Zone.Shelf; state.Drop = null; near = state.IsPeeking = false; if (dragsOut || e.Data.GetData(DataFormats.FileDrop) is not string[] files) { Render(Move.Close); return; }
        e.Effects = e.AllowedEffects.HasFlag(DragDropEffects.Link) ? DragDropEffects.Link : DragDropEffects.Copy;
        if (zone == Zone.Share) { Render(Move.Close); Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Share(files)); return; }
        Keep(files); state.Open = Page.Shelf; heldUntil = Environment.TickCount64 + 1600; Render(Move.Open); Settle();
    }

    void Keep(string[] files) { foreach (var f in files) { prefs.Shelf.Remove(f); prefs.Shelf.Add(f); } if (prefs.Shelf.Count > 24) prefs.Shelf.RemoveRange(0, prefs.Shelf.Count - 24); ShowShelf(); SaveAsked?.Invoke(); }
    void ShelfChanged() { ShowShelf(); SaveAsked?.Invoke(); Render(Move.Flash); }
    public event Action? SaveAsked;

    void Share(string[] files)
    {
        files = [.. files.Where(Exists)]; if (files.Length == 0) return; if (state.Open != null) Close();
        if (Sharing.Share(handle, files)) Word("share", "Sharing " + (files.Length == 1 ? System.IO.Path.GetFileName(files[0]) : $"{files.Length} files")); else Word("x", "Windows couldn't share this");
    }

    void DragsFrom(FrameworkElement from, Func<string[]> files)
    {
        Point at = default; bool held = false;
        from.PreviewMouseLeftButtonDown += (_, e) => { held = true; at = e.GetPosition(root); }; from.PreviewMouseLeftButtonUp += (_, _) => held = false;
        from.PreviewMouseMove += (_, e) =>
        {
            if (!held || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(root) - at).Length < 5) return; held = false; var list = files().Where(Exists).ToArray(); if (list.Length == 0) return;
            dragsOut = true; hover.Clear(); var left = new DispatcherTimer(TimeSpan.FromMilliseconds(60), DispatcherPriority.Input, (s, _) => { if (!Inside(lastX, lastY, 12) && state.Open != null) Close(); }, Dispatcher); left.Start();
            try { if (DragDrop.DoDragDrop(from, new DataObject(DataFormats.FileDrop, list), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link) != DragDropEffects.None) { foreach (var f in list) prefs.Shelf.Remove(f); ShelfChanged(); } }
            finally { left.Stop(); dragsOut = false; isIn = Inside(lastX, lastY, 12); Settle(); }
        };
    }

    void Press(object sender, MouseButtonEventArgs e) { moved = false; if (state.Mode is Mode.Winding or Mode.Drop) return; pressed = true; pressedAt = e.GetPosition(root); }
    void Drag(object sender, MouseEventArgs e)
    {
        if (!pressed || !prefs.WindsClock) return; var p = e.GetPosition(root); double dx = p.X - pressedAt.X, dy = p.Y - pressedAt.Y;
        if (state.Pull == null) { if (dy < 7 || dy < Math.Abs(dx) || !root.CaptureMouse()) return; hover.Clear(); moved = true; pointed = null; state.Pull = new(h.X); state.Flash = null; state.Activity = null; state.IsPeeking = false; Render(Move.Open); }
        state.Pull!.By = Math.Max(0, dy); state.Pull.Stop = TimerStops.At(dy, state.Pull.Stop); Render(Move.Hold);
    }
    void Release(object sender, MouseButtonEventArgs e)
    {
        bool was = pressed; pressed = false; if (state.Pull != null) { root.ReleaseMouseCapture(); return; } if (!was || moved) return;
        if (state.Mode == Mode.Ringing) Quiet(); else if (state.Activity == Activity.Caught) OpenUp(Page.Shelf); else if (state.Activity == Activity.Claude) { activity.Clear(); state.Activity = null; Render(Move.Close); ClaudeLine.BringForward(noteApps); } else if (state.Activity == Activity.Midnight) StopCelebration(); else if (state.Open == null) OpenUp();
    }
    void EndPull() { int? s = state.Pull!.Stop; isIn = Inside(lastX, lastY); if (s is { } n) StartAt(n); else { state.Pull = null; Render(Move.Open); Settle(); } }

    void Show(Flash what, double ms) { if (isFull) return; if (state.Open != null && what is not (Flash.Level or Flash.Keyboard)) Close(); state.Flash = what; Render(Move.Flash); flashes.Set(ms, () => { state.Flash = null; Render(Move.Close); }); }
    void Word(string icon, string text) { wordIcon.Icon = icon; wordText.Text = text; Show(Flash.Word, 2200); }
    void Show(Activity what, double ms) { if (isFull) return; if (state.Open != null) Close(); state.Flash = null; state.Activity = what; Render(Move.Open); EndActivity(ms); }
    void EndActivity(double ms) => activity.Set(ms, () => { if (state.Activity == Activity.Caught) { flyX.To(-75 + 25, Move.Close); flyY.To(14, Move.Close); flyS.To(.3, Move.Close); flyO.To(0, Move.Soft, true); } state.Activity = null; Render(Move.Close); });

    public void ShowLevel(bool strains)
    {
        double v = sound.IsMuted ? 0 : sound.Level; string icon = v <= .001 ? "voloff" : sound.Output?.IsHeadphones == true ? "ears" : "vol"; levelIcon.Icon = headLevelIcon.Icon = icon; bool jumps = state.Flash != Flash.Level;
        level.Set(v, jumps); headLevel.Set(v, jumps); Show(Flash.Level, 1500); if (strains) { level.Strain(); headLevel.Strain(); }
    }
    public void ShowKeyboard(int at, IReadOnlyList<string> names, bool caps, bool byCaps) { languages.Set(names, at); headLanguages.Set(names, at); capsIcon.Opacity = caps ? 1 : .4; views["keyboard"].Root.Width = languages.Width + 56; System.Windows.Controls.Canvas.SetLeft(views["keyboard"].Root, (Wide - languages.Width - 56) / 2); Show(Flash.Keyboard, 1500); }
    public void ShowPower(int percent) { powerText.Text = $"{percent}%"; batteryFill.Width = Math.Max(2, 22.6 * percent / 100); Show(Flash.Power, 3000); }
    public async void ShowOutput(SoundOutput o)
    {
        if (layout != null) Render(Move.Flash); if (!o.IsHeadphones) return; earsName.Text = o.Name; earsText.Text = $"Connected · Volume {sound.Level * 100:0}%"; Show(Activity.Headphones, 5000);
        for (int i = 0; i < 3; i++) { if (await o.Battery() is { } left) { if (earsName.Text == o.Name) earsText.Text = $"Connected · {left}% battery"; return; } await Task.Delay(1200); }
    }

    public async void Catch(string path)
    {
        Keep([path]); caughtName.Text = System.IO.Path.GetFileName(path); long size = 0; try { size = new FileInfo(path).Length; } catch (IOException) { } caughtText.Text = "On the shelf · " + CaughtFiles.Size(size);
        var picture = await Task.Run(() => Shell.Picture(path, 112)); flyer.Background = picture != null ? new ImageBrush(picture) { Stretch = Stretch.Uniform } : null; flyX.Jump(0); flyY.Jump(200); flyS.Jump(2.2); flyO.Jump(0);
        Show(Activity.Caught, 4000); if (state.Activity != Activity.Caught) return; flyX.To(-450 / 2.0 + 67, Move.Open); flyY.To(42, Move.Open); flyS.To(1, Move.Open); flyO.To(1, Move.Fade, true);
    }

    public void CallChanged(string? app)
    {
        if (app != null && prefs.ShowsCalls) { state.Call = new(app, null) { Seconds = 4 }; smallCall.Text = callTime.Text = TimeText.Of(4); Render(Move.Open); return; }
        if (state.Call is not { IsOver: false } c) return; if (c.IsMuted) sound.MuteMicrophone(false); c.IsMuted = false; c.IsOver = true; if (state.Open == Page.Call) state.Open = Page.Music; Render(Move.Open);
        var end = new Delay(); end.Set(1800, () => { if (state.Call == c) { state.Call = null; Render(Move.Close); } });
    }
    void ToggleMute() { if (state.Call is not { IsOver: false } c) return; if (sound.MuteMicrophone(!c.IsMuted)) c.IsMuted = !c.IsMuted; Render(Move.Flash); }

    MenuWindow? menu;
    void Pop(IReadOnlyList<MenuEntry> items, double x, double y, bool fromRight) { hover.Clear(); menu?.Close(); var m = new MenuWindow(items, Pane.Tint, screen, dpi, new((int)(screen.Left + screen.Width / 2.0 + x * scale), (int)(screen.Top + y * scale)), fromRight); menu = m; m.Closed += (_, _) => { if (menu == m) menu = null; isIn = Inside(lastX, lastY, state.Open != null ? 12 : 0); Settle(); }; m.Open(); }
    void ShowMenu() => Pop(MainMenu(), lastX, Math.Min(lastY + 6, h.X), false);
    public void TrayMenu(Px at) { var m = new MenuWindow(MainMenu(), Pane.Tint, screen, dpi, at, true); m.Open(); }
    List<MenuEntry> MainMenu() => [.. state.Call is { IsOver: false } ? new MenuEntry[] { new("Hide this call", null, HideCall) } : [], new("Settings…", null, () => SettingsAsked?.Invoke()), new("Lyrics in the island", prefs.PinsLyrics, () => { prefs.PinsLyrics = !prefs.PinsLyrics; PrefsChanged?.Invoke(); }), new("Open at startup", Startup.IsOn, () => { Startup.IsOn = !Startup.IsOn; PrefsChanged?.Invoke(); }), new("Quit Islet", null, () => QuitAsked?.Invoke())];
    void ShowOutputs() { var now = sound.Output?.Id; Pop([.. sound.Outputs().Select(o => new MenuEntry(o.Name, o.Id == now, () => sound.Use(o)))], IslandLayout.OpenWidth / 2 - 24, 178, true); }

    public void Leave(Action then) { isClosing = true; state.Open = null; show?.Stop(); season.Stop(); Quiet(); var d = new Delay(); d.Set(320, then); }
}
