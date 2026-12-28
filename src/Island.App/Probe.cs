#if PROBE
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Island.App.Services;
using Island.App.Ui;
using Island.Core;

namespace Island.App;

/// <summary>Test builds only: runs commands from the standard input, one per line.</summary>
static class Probe
{
    const string Song = "[00:06.00]Last lights along the avenue\n[00:11.00]Every window humming low\n[00:16.00]The driver nods, he knows my stop\n[00:21.50]And I know where the late roads go\n[00:27.00]\n[00:31.00]Take the long way, night bus\n[00:36.00]Nobody is waiting up\n[00:41.00]City folds behind the glass\n[00:46.00]Cold tea in a paper cup\n[00:51.00]Take the long way, night bus\n[00:56.00]Leave the morning where it is\n[01:01.00]\n[01:06.00]Rain is drawing on the window";

    [System.Runtime.InteropServices.DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(nint process, [System.Runtime.InteropServices.Out] byte[] all, int size);
    /// <summary>What Task Manager shows as the memory of an app.</summary>
    static long Shown(Process p) { var all = new byte[96]; BitConverter.TryWriteBytes(all, 96); return GetProcessMemoryInfo(p.Handle, all, 96) ? BitConverter.ToInt64(all, 80) >> 20 : -1; }

    public static void Start(App app, IslandWindow island, Media media, Preferences prefs, Sound sound, Func<SettingsWindow> settings, Action changed)
    {
        if (!Console.IsInputRedirected) return; if (Environment.GetCommandLineArgs().Contains("--alone")) island.Sheet = LyricSheet.Parse(Song); var ui = island.Dispatcher; SettingsWindow? open = null;
        var me = Process.GetCurrentProcess(); TimeSpan cpu = default; long at = 0;
        void Say(string s) { Console.Out.WriteLine(s); Console.Out.Flush(); }
        new Thread(() =>
        {
            Thread.Sleep(900); string? line;
            while ((line = Console.In.ReadLine()) != null)
            {
                var p = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries); if (p.Length == 0) continue; string a = p.Length > 1 ? p[1] : "";
                try
                {
                    if (p[0] == "wait") { Thread.Sleep(int.Parse(a)); continue; }
                    if (p[0] == "cursor") { var c = a.Split(' ').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray(); var (m, s) = Native.MainScreen(); Watcher.Pretend = new((int)(m.Left + m.Width / 2 + c[0] * s), (int)(m.Top + c[1] * s)); continue; }
                    if (p[0] == "quit") { ui.Invoke(() => app.Shutdown()); return; }
                    ui.Invoke(() =>
                    {
                        switch (p[0])
                        {
                            case "music": media.Pretend(a == "off" ? null : new("Night Bus", "Lola Marsden", "Late Roads", 96, "probe"), a != "off" && a != "paused", 32); break;
                            case "shot": Shot(island, island.Pane, a, 560 * prefs.Zoom, 360 * prefs.Zoom); break;
                            case "setshot": open!.Go(a.Split(' ')[1]); ui.Invoke(() => { }, DispatcherPriority.Background); Thread.Sleep(1); Shot(open, open.Pane0, a.Split(' ')[0], open.Width, open.Height); break;
                            case "go": open!.Go(a); break;
                            case "startup": if (a != "") Startup.IsOn = a == "on"; Say("startup: " + Startup.IsOn); break;
                            case "closesettings": open!.Close(); open = null; break;
                            case "settings": open = settings(); break;
                            case "without": Motion.Without = [.. a.Split(' ')]; break;
                            case "log": Motion.Slow.Clear(); Motion.Log = []; cpu = me.TotalProcessorTime; at = Stopwatch.GetTimestamp(); break;
                            case "report":
                                me.Refresh(); double secs = Stopwatch.GetElapsedTime(at).TotalSeconds, used = (me.TotalProcessorTime - cpu).TotalSeconds / secs * 100; var f = Motion.Log!.Skip(1).Order().ToList(); Motion.Log = null;
                                Say($"{a}: cpu {used:0.0}% of a core, private {me.PrivateMemorySize64 >> 20} MB, working {me.WorkingSet64 >> 20} MB" + (f.Count > 5 ? $", frames {f.Count}, median {f[f.Count / 2]:0.0} ms, p95 {f[(int)(f.Count * .95)]:0.0}, max {f[^1]:0.0}, slow {Motion.Slow.Count}: {string.Join(" ", Motion.Slow.Take(14))}" : ", no animation")); break;
                            case "pref": var q = a.Split(' '); typeof(Preferences).GetProperty(q[0])!.SetValue(prefs, q[1] == "on"); changed(); break;
                            case "mem":
                                me.Refresh(); Say($"{a}: {Shown(me)} MB in Task Manager, private {me.PrivateMemorySize64 >> 20} MB, .NET {GC.GetTotalMemory(false) >> 20} MB, threads {me.Threads.Count}, handles {me.HandleCount}"); break;

                            case "setvol": sound.Level = double.Parse(a, CultureInfo.InvariantCulture); break;
                            case "size": prefs.Size = int.Parse(a); changed(); break;
                            case "vol": Say($"{a}: volume {sound.Level * 100:0}"); break;
                            case "track": Say($"{a}: " + (media.Track is { } t && t.Title.StartsWith("Test ") ? $"{t.Title} / {t.Artist} / {t.Album} / {t.Length:0}s at {media.Position:0.0} playing={media.IsPlaying} seek={media.CanSeek} cover={media.Cover?.PixelWidth}x{media.Cover?.PixelHeight}" : media.Track == null ? "none" : "another app")); break;
                            case "players-on": _ = media.Start(); break;
                            case "only": prefs.Player = a == "" ? null : a; island.ApplyPrefs(); break;
                            case "toggle": media.Toggle(); break;
                            case "onlypause": if (media.IsPlaying) media.Toggle(); break;
                            case "next": media.Next(); break;
                            case "seek": media.Seek(double.Parse(a)); break;
                            case "jump": media.Jump(double.Parse(a)); break;
                            case "players": Say("players: " + string.Join(", ", prefs.KnownPlayers.Select(id => Shell.App(id)).Select(x => x.Name + (x.Icon == null ? " (no icon)" : " (icon)")))); break;
                            case "lyrics": var w = a.Split('|'); _ = new LyricsFinder().Find(new(w[0], w[1], w[2], double.Parse(w[3]), "")).ContinueWith(r => Say($"lyrics for {w[0]}: {(r.Result.Sheet is { } l ? l.Lines.Count + " timed lines" : "none")}")); break;
                            case "outputs": Say("sound outputs: " + sound.Outputs().Count + ", level " + (sound.Level > 0 ? "read" : "0")); break;
                            case "paper": Paper(a); break;
                            case "state": Say($"{a}: {island.Describe()}"); break;
                            default: island.Do(p[0], a); break;
                        }
                    });
                }
                catch (Exception e) { Say("ERROR " + line + ": " + e); }
            }
        }) { IsBackground = true }.Start();
        app.DispatcherUnhandledException += (_, e) => Say("CRASH " + e.Exception);
    }

    static Window? paper;
    static void Paper(string kind)
    {
        paper?.Close(); paper = null; if (kind == "off") return; var (m, s) = Native.MainScreen();
        Brush b = kind switch { "white" => new SolidColorBrush(Color.FromRgb(250, 249, 246)), "sky" => new LinearGradientBrush([new(Color.FromRgb(64, 140, 235), 0), new(Color.FromRgb(170, 215, 250), .5), new(Color.FromRgb(255, 190, 150), 1)], 40), "red" => new LinearGradientBrush([new(Color.FromRgb(240, 70, 60), 0), new(Color.FromRgb(120, 30, 130), 1)], 20), _ => new LinearGradientBrush([new(Color.FromRgb(10, 16, 46), 0), new(Color.FromRgb(70, 50, 110), 1)], 60) };
        var text = new System.Windows.Controls.TextBlock { Text = string.Concat(Enumerable.Repeat("Words behind the glass  ", 60)), TextWrapping = TextWrapping.Wrap, FontSize = 18, Margin = new(30), Foreground = kind == "white" ? Brushes.Black : Brushes.White, Opacity = .8 };
        paper = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowActivated = false, ShowInTaskbar = false, Topmost = false, Width = 1000, Height = 800, Left = m.Left / s + m.Width / s / 2 - 500, Top = m.Top / s, Background = b, Content = text }; paper.Topmost = true; paper.Show();
    }

    static void Shot(Window w, GlassPane pane, string file, double width, double height)
    {
        var root = (FrameworkElement)w.Content; var (_, s) = Native.MainScreen(); var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            lock (pane.Gate) if (pane.HasImage) { var b = BitmapSource.Create(pane.Width, pane.Height, 96, 96, PixelFormats.Bgr32, null, (byte[])pane.Pixels.Clone(), pane.Width * 4); dc.DrawImage(b, new(0, 0, width, height)); } else dc.DrawRectangle(Brushes.SlateGray, null, new(0, 0, width, height));
        }
        var t = new RenderTargetBitmap((int)(width * 2), (int)(height * 2), 192, 192, PixelFormats.Pbgra32); t.Render(v); t.Render(root); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(t)); using var f = File.Create(file); e.Save(f);
    }
}
#endif
