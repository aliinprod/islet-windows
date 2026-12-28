#if PROBE
using System.Windows.Media;
using System.Windows;
using System.Windows.Input;
using Island.Core;

namespace Island.App.Ui;

sealed partial class IslandWindow
{
    public string Describe() => $"{state.Mode}{(state.Flash is { } f ? "/" + f : "")}{(state.Drop is { } z ? "/" + z : "")}{(state.Call is { } c ? $" call={c.App} over={c.IsOver}" : "")} page={state.Open} {w.X:0}x{h.X:0} full={isFull} hidden={hidden.X:0.0} through={isTransparent} in={isIn} lyrics={state.HasLyrics} clock={digits.Text} shelf={prefs.Shelf.Count} light={Theme.IsLight} tint={Pane.Tint.Alpha:0.00} at={Left:0},{Top:0} {ActualWidth:0}x{ActualHeight:0}";
    public void Do(string what, string a)
    {
        switch (what)
        {
            case "open": OpenUp(a == "" ? null : Enum.Parse<Page>(a)); break;
            case "close": Close(); break;
            case "timer": StartAt(int.Parse(a)); break;
            case "ring": RingNow(300); alarm?.Stop(); break;
            case "quiet": Quiet(); break;
            case "clear": state.Clock = null; state.Call = null; state.Open = null; Render(Move.Close); break;
            case "call": CallChanged(a == "" ? null : a); break;
            case "mute": if (state.Call is { } c) { c.IsMuted = !c.IsMuted; Render(Move.Flash); } break;
            case "level": level.Set(double.Parse(a, System.Globalization.CultureInfo.InvariantCulture), state.Flash != Flash.Level); headLevel.Set(.4, true); Show(Flash.Level, 1500); break;
            case "lang": ShowKeyboard(int.Parse(a), ["EN", "UZ", "RU"], false, false); break;
            case "power": ShowPower(82); break;
            case "ears": earsName.Text = "Headphones"; earsText.Text = "Connected · Volume 42%"; Show(Activity.Headphones, 5000); break;
            case "word": Word("share", a); break;
            case "catch": Catch(a); break;
            case "keep": Keep([a]); break;
            case "empty": prefs.Shelf.Clear(); ShowShelf(); Render(Move.Close); break;
            case "pin": prefs.PinsLyrics = a == "on"; ApplyPrefs(); break;
            case "pull": state.Pull ??= new(h.X); state.Pull.By = double.Parse(a); state.Pull.Stop = TimerStops.At(state.Pull.By, state.Pull.Stop); Render(Move.Hold); break;
            case "letgo": EndPull(); break;
            case "drop": state.Drop = Enum.Parse<Zone>(a); Render(Move.Open); break;
            case "nodrop": state.Drop = null; Render(Move.Close); break;
            case "full": Front(a == "on", false); break;
            case "now": Ahead = DateTime.Parse(a, System.Globalization.CultureInfo.InvariantCulture) - DateTime.Now; glanced = -4_000_000; rested = true; Season(); break;
            case "rest": Rest = a == "" ? null : double.Parse(a); Season(); break;
            case "celebrated": prefs.Celebrated = int.Parse(a); break;
            case "celebrate": ToggleCelebration(); break;
            case "lock": Locked(a == "on"); break;
            case "claude": ClaudeSaid(new(a.StartsWith('?'), a.TrimStart('?'), Guid.NewGuid().ToString()), []); break;
            case "claudeswitch": Console.WriteLine($"claude switch {a}: done {Services.ClaudeLine.Turn(a == "on")}, now on {Services.ClaudeLine.IsOn}"); break;
            case "favorites": Play(Found.Favorites); break;
            case "vibe": Play(Found.Vibe); break;
            case "like": Like(); break;
            case "liked": Console.WriteLine($"{a}: liked {liked?.ToString() ?? "unknown"}, icon {heartIcon.Icon}, shown {heart.IsVisible}"); break;
            case "heard": Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out var fp); Console.WriteLine($"{a}: in front {(fp == Environment.ProcessId ? "the island" : System.Diagnostics.Process.GetProcessById((int)fp).ProcessName is var fn && fn.All(char.IsAscii) ? fn : "Yandex Music")}, playing {media.IsPlaying}, the chosen song {(found.Count > 0 && media.Track is { } mt && mt.Title.StartsWith(found[chosen].Name, StringComparison.OrdinalIgnoreCase))}, page {state.Open}, note '{wordText.Text}'"); break;
            case "idle": Console.WriteLine($"nobody has touched the PC for {Native.Idle:0} s"); break;
            case "hello": Show(Activity.Hello, 5000); break;
            case "loads": Loads([.. a.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select((n, i) => new Services.Loading($"C:\\x\\film {i}.mkv.crdownload", i == 0 ? "film.mkv" : null, long.Parse(n)))]); break;
            case "battery": _ = Task.Run(async () => { foreach (var o in sound.Outputs()) Console.WriteLine($"output {(o.IsHeadphones ? "headphones" : "other")}: device id {(o.Device == default ? "missing" : "read")}, battery {(await o.Battery())?.ToString() ?? "not reported"}"); }); break;
            case "offline": Sheet = null; Services.LyricsFinder.Breaks = int.Parse(a); break;
            case "type": Turn(Island.Core.Page.Search); field.Text = a; break;
            case "words": field.Text = a; break;
            case "finds": Console.WriteLine($"found {found.Count}: " + string.Join(" | ", found.Select(f => $"{f.Title} / {f.Detail} -> {f.Link}")) + $" note='{searchNote.Text}' covers={finds.Children.OfType<Tap>().Count(t => ((System.Windows.Controls.Border)((System.Windows.Controls.StackPanel)((System.Windows.Controls.Grid)t.Content).Children[1]).Children[0]).Child == null)} active={IsActive} typing={field.IsKeyboardFocused}"); break;
            case "key": { var k = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(this), 0, Enum.Parse<Key>(a)) { RoutedEvent = PreviewKeyDownEvent }; field.RaiseEvent(k); break; }
            case "sky": Console.WriteLine($"weather: {weather.Now} in {weather.Where}, trouble '{weather.Trouble}', guess {Services.WeatherStation.Guess}"); break;
            case "city": prefs.City = a == "" ? null : a; ApplyPrefs(); break;
            case "season": Console.WriteLine($"season: {year?.Words}, garland {garland.IsShown}, lights {(lights.IsEnabled ? lights.Interval.TotalMilliseconds : 0)} ms, snow {snow.IsShown}, counts {state.CountsYear}, digit '{bigDigit.Text}', celebrating {IsCelebrating}, celebrated {prefs.Celebrated}"); break;
            case "tilemenu": TileMenu(prefs.Shelf[0]); break;
            case "longtitle": title.Text = a; break;
            case "fire": { var q = a.Split(' '); var f = new Services.Fireworks(2560, 1440, Spelled(2027), 7); foreach (var t in q.Skip(1)) { var px = f.Picture(double.Parse(t, System.Globalization.CultureInfo.InvariantCulture), out var ms); Console.WriteLine($"fireworks at {t}: {ms:0.0} ms to draw"); if (q[0] == "-") continue; var b = System.Windows.Media.Imaging.BitmapSource.Create(2560, 1440, 96, 96, PixelFormats.Pbgra32, null, px, 2560 * 4); var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(40, 70, 120), Color.FromRgb(120, 90, 130), 60), null, new(0, 0, 1280, 720)); d.DrawImage(b, new(0, 0, 1280, 720)); } var r = new System.Windows.Media.Imaging.RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32); r.Render(v); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(r)); using var o = System.IO.File.Create($"{q[0]}-{t}.png"); e.Save(o); } break; }
            case "firecost": { var cost = Services.Fireworks.Costs.Order().ToList(); var g = Services.Fireworks.Gaps.Order().ToList(); if (cost.Count > 9) Console.WriteLine($"fireworks: {cost.Count} frames, drawing median {cost[cost.Count / 2]:0.0} ms, p95 {cost[(int)(cost.Count * .95)]:0.0}, max {cost[^1]:0.0}; between frames median {g[g.Count / 2]:0.0}, p95 {g[(int)(g.Count * .95)]:0.0}, max {g[^1]:0.0}"); else Console.WriteLine("no fireworks"); break; }
            case "menu": ShowMenu(); break;
            case "menushot": if (menu?.Content is FrameworkElement m) { var t = new System.Windows.Media.Imaging.RenderTargetBitmap(560, 640, 192, 192, PixelFormats.Pbgra32); var bg = new DrawingVisual(); using (var d = bg.RenderOpen()) d.DrawRectangle(Brushes.LightSteelBlue, null, new(0, 0, 280, 320)); t.Render(bg); t.Render(m); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(t)); using var f = System.IO.File.Create(a); e.Save(f); } else Console.WriteLine("no menu"); break;
            case "nomenu": menu?.Close(); break;
            default: throw new ArgumentException(what);
        }
    }
}
#endif
