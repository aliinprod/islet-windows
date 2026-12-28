using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using Island.Core;

namespace Island.App.Services;

/// <summary>Has Yandex Music play a song by pressing its own play button. Its window is see-through meanwhile and goes back to where it was.</summary>
static class YandexPlayer
{
    delegate bool Each(nint h, nint l);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each e, nint l);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(nint h, Each e, nint l);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(nint h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(nint h, out uint key, out byte alpha, out uint flags);
    [DllImport("user32.dll")] static extern bool LockSetForegroundWindow(uint how);
    [DllImport("kernel32.dll")] static extern nint OpenProcess(uint access, bool inherit, uint id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(nint p, uint flags, StringBuilder into, ref int size);

    const int Layered = 0x80000; const uint Keep = 0x13;
    static int busy;
#if PROBE
    public static Action<string> Say = s => Console.WriteLine("  " + s);
#endif

    static string? Program()
    {
        using var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"yandexmusic\shell\open\command");
        return k?.GetValue(null) is string s && s.StartsWith('"') && s.IndexOf('"', 1) is > 1 and var end ? s[1..end] : null;
    }

    static string Class(nint h) { var s = new StringBuilder(64); Native.GetClassName(h, s, 64); return s.ToString(); }

    static nint Window(string program)
    {
        nint found = 0;
        EnumWindows((h, _) =>
        {
            if (Class(h) != "Chrome_WidgetWin_1" || !Native.GetWindowRect(h, out var r) || r.Width < 100) return true;
            Native.GetWindowThreadProcessId(h, out var id); var p = OpenProcess(0x1000, false, id); if (p == 0) return true;
            var name = new StringBuilder(1024); int size = 1024; bool mine = QueryFullProcessImageName(p, 0, name, ref size) && string.Equals(name.ToString(), program, StringComparison.OrdinalIgnoreCase); CloseHandle(p);
            if (mine) found = h; return !mine;
        }, 0);
        return found;
    }

    static bool IsTop(nint h) => (Native.GetWindowLong(h, Native.ExStyle) & 8) != 0;
    static bool IsCloaked(nint h) => DwmGetWindowAttribute(h, 14, out var c, 4) == 0 && c != 0;
    [DllImport("user32.dll")] static extern nint GetWindow(nint h, uint which);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h, int what, out int value, int size);
    static nint Page(nint window) { nint page = 0; EnumChildWindows(window, (h, _) => { if (Class(h) != "Chrome_RenderWidgetHostHWND" || !Native.IsWindowVisible(h)) return true; page = h; return false; }, 0); return page; }

    static void Veil(nint h) { Native.SetWindowLong(h, Native.ExStyle, Native.GetWindowLong(h, Native.ExStyle) | Layered); SetLayeredWindowAttributes(h, 0, 0, 2); }
    static void Unveil(nint h) { SetLayeredWindowAttributes(h, 0, 255, 2); Native.SetWindowLong(h, Native.ExStyle, Native.GetWindowLong(h, Native.ExStyle) & ~Layered); }

    /// <summary>If Islet was ended halfway, the player's window would stay see-through.</summary>
    public static void Heal()
    {
        if (Program() is { } program && Window(program) is var h && h != 0 && (Native.GetWindowLong(h, Native.ExStyle) & Layered) != 0 && GetLayeredWindowAttributes(h, out _, out var alpha, out var flags) && (flags & 2) != 0 && alpha == 0) Unveil(h);
    }

    /// <param name="over">The window that has to stay above the player's.</param>
    /// <param name="plays">Whether it's heard by now.</param>
    public static async Task<bool> Play(Found f, nint over, Func<bool> plays)
    {
        if (Program() is not { } program || Interlocked.Exchange(ref busy, 1) == 1) return false;
        nint front = Native.GetForegroundWindow(); LockSetForegroundWindow(1);
#if PROBE
        Say($"in front before: {(front == over ? "the island" : "another window")}");
#endif
        try { return await Task.Factory.StartNew(() => Work(f, program, front, over, plays), TaskCreationOptions.LongRunning); }
        finally { LockSetForegroundWindow(2); busy = 0; }
    }

    /// <summary>Its window isn't to take the keyboard from the one that had it.</summary>
    static bool GiveBack(nint window, nint front)
    {
        if (front == window || front == 0 || Native.GetForegroundWindow() != window) return true;
        uint mine = GetCurrentThreadId(), its = Native.GetWindowThreadProcessId(window, out _); AttachThreadInput(mine, its, true); Native.SetForegroundWindow(front); AttachThreadInput(mine, its, false);
#if PROBE
        Say($"it came to the front, given back {Native.GetForegroundWindow() != window}");
#endif
        return Native.GetForegroundWindow() != window;
    }

    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);

    static bool Work(Found f, string program, nint front, nint over, Func<bool> plays)
    {
        var w = Stopwatch.StartNew(); nint window = Window(program); bool wasThere = window != 0, wasSeen = wasThere && Native.IsWindowVisible(window), wasSmall = wasThere && Native.IsIconic(window), veiled = false, raised = false; int tries = 0;
        nint above = 0; if (wasSeen && !wasSmall) for (above = GetWindow(window, 3); above != 0 && !(Native.IsWindowVisible(above) && !Native.IsIconic(above) && !IsCloaked(above)); above = GetWindow(above, 3)) { }
        try
        {
            if (wasThere) { Veil(window); veiled = true; }
            bool Send() { try { Process.Start(new ProcessStartInfo(program) { ArgumentList = { f.Link }, UseShellExecute = false })?.Dispose(); return true; } catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException) { return false; } }
            if (!Send()) return false; bool again = false;
            double until = wasThere ? 12000 : 40000;
            while (w.ElapsedMilliseconds < until)
            {
                if (!again && wasThere && tries == 0 && w.ElapsedMilliseconds > 3500) { again = true; Send(); }
                if (window == 0) { window = Window(program); if (window == 0) { Thread.Sleep(10); continue; } Veil(window); veiled = true; }
                GiveBack(window, front);
                var page = Page(window); if (!raised && Native.IsWindowVisible(window) && !Native.IsIconic(window)) { raised = true; Native.SetWindowPos(window, over, 0, 0, 0, 0, Keep); }
                if (page == 0 || Native.IsIconic(window)) { Thread.Sleep(20); continue; }
                var look = Task.Run(() => Press(page, f)); if (!look.Wait(5000)) return false;
                if (look.Result == null) { Thread.Sleep(90); continue; } if (look.Result == false) return true;
                double from = w.ElapsedMilliseconds; bool heard = false; while (!(heard = plays()) && w.ElapsedMilliseconds - from < 3500) { GiveBack(window, front); Thread.Sleep(30); }
#if PROBE
                Say($"pressed, heard {heard} after {w.ElapsedMilliseconds} ms, came to the front {Native.GetForegroundWindow() == window}");
#endif
                if (heard) return true; if (++tries == 2) return false;
            }
            return false;
        }
        finally
        {
            if (veiled)
            {
                bool stays = GiveBack(window, front);
                if (raised) Native.SetWindowPos(window, -2, 0, 0, 0, 0, Keep);
                if (!stays) Native.ShowWindow(window, 6); else if (wasSeen && !wasSmall) { if (above != 0 && !IsTop(above) && Native.IsWindowVisible(above)) Native.SetWindowPos(window, above, 0, 0, 0, 0, Keep); }
                else if (wasThere && !wasSeen) Native.ShowWindow(window, 0); else Native.ShowWindow(window, 7);
                Unveil(window);
            }
        }
    }

    [ThreadStatic] static int asked;
    static List<AutomationElement> Inside(AutomationElement e) { asked++; return [.. e.FindAll(TreeScope.Children, Automation.RawViewCondition).Cast<AutomationElement>()]; }
    static char Kind(AutomationElement e) => e.Cached.ControlType is var t && t == ControlType.Button ? 'b' : t == ControlType.Text ? 't' : t == ControlType.Hyperlink ? 'l' : '.';
    static IEnumerable<AutomationElement> All(AutomationElement e) { foreach (var c in Inside(e)) { yield return c; if (Kind(c) != 'b') foreach (var d in All(c)) yield return d; } }
    /// <summary>All but the panel of a song that was open before.</summary>
    static IEnumerable<AutomationElement> Around(AutomationElement e)
    {
        foreach (var c in Inside(e))
        {
            yield return c; if (Kind(c) == 'b') continue; var kids = Inside(c); if (kids.Count > 3 && Kind(kids[0]) == 'b' && Kind(kids[1]) != 'b' && kids.Count(k => Kind(k) == 'b') >= 3) yield break;
            foreach (var k in kids) { yield return k; if (Kind(k) != 'b') foreach (var d in Around(k)) yield return d; }
        }
    }
    static List<Piece> Read(List<AutomationElement> all) => [.. all.Select(e => new Piece(Kind(e), e.Cached.Name ?? ""))];

    /// <summary>The song's own panel is the last thing on the page that begins with a button and has two more, so the page is searched from its end.</summary>
    static AutomationElement? Panel(AutomationElement e, Found f, int deep)
    {
        if (deep > 24 || asked > 260) return null; var inside = Inside(e);
        if (inside.Count > 3 && Kind(inside[0]) == 'b' && inside.Count(c => Kind(c) == 'b') >= 3) { var all = All(e).ToList(); int i = PlayButton.Find(Read(all), f); if (i >= 0) return all[i]; }
        for (int i = inside.Count - 1; i >= 0; i--) if (Kind(inside[i]) == '.' && inside[i].Cached.ControlType != ControlType.List && Panel(inside[i], f, deep + 1) is { } found) return found;
        return null;
    }

    static AutomationElement? Heading(AutomationElement root, Found f)
    {
        var seen = new List<AutomationElement>(); foreach (var e in Around(root)) { seen.Add(e); if (seen.Count > 500) break; if (Kind(e) == 'b' && PlayButton.Find(Read(seen), f) is >= 0 and var i) return seen[i]; }
#if PROBE
        Say("heading not found among " + string.Join(" ", seen.Where(e => Kind(e) != '.').Take(30).Select(e => $"{Kind(e)}[{e.Cached.Name}]")));
#endif
        return null;
    }

    /// <returns>True once it's pressed, false if it plays already, null if the button isn't there yet.</returns>
    static bool? Press(nint page, Found f)
    {
#if PROBE
        var w = Stopwatch.StartNew();
#endif
        asked = 0;
        try
        {
            var ask = new CacheRequest { AutomationElementMode = AutomationElementMode.Full, TreeFilter = Automation.RawViewCondition }; ask.Add(AutomationElement.NameProperty); ask.Add(AutomationElement.ControlTypeProperty);
            using (ask.Activate())
            {
                var root = AutomationElement.FromHandle(page); var at = root.TryGetCurrentPattern(ValuePattern.Pattern, out var v) ? ((ValuePattern)v).Current.Value : null;
#if PROBE
                if (at != null && !PlayButton.IsPage(at, f)) Say("still at " + at);
#endif
                if (at != null && !PlayButton.IsPage(at, f)) return null;
                var found = f.IsArtist || f.Place != null ? Heading(root, f) : Panel(root, f, 0);
#if PROBE
                Say($"looked at {asked} places in {w.ElapsedMilliseconds} ms, {(found == null ? "nothing yet" : $"button [{found.Cached.Name}]")}");
#endif
                if (found == null) return null; if (PlayButton.IsPause(found.Cached.Name)) return false; var b = found.Current.BoundingRectangle; for (int i = 0, still = 0; i < 20 && still < 2; i++) { Thread.Sleep(f.IsArtist ? 90 : 45); var now = found.Current.BoundingRectangle; still = now == b ? still + 1 : 0; b = now; }
                if (found.Current.Name != found.Cached.Name || !found.Current.IsEnabled) return null; if (b.IsEmpty || b.Width < 4 || !Native.GetWindowRect(page, out var r)) return null;
                int x = (int)(b.X + b.Width / 2) - r.Left, y = (int)(b.Y + b.Height / 2) - r.Top; if (x < 0 || y < 0 || x >= r.Width || y >= r.Height) return null;
                nint spot = (nint)(y << 16 | x); Native.PostMessage(page, 0x200, 0, spot); Thread.Sleep(30); Native.PostMessage(page, 0x201, 1, spot); Thread.Sleep(50); Native.PostMessage(page, 0x202, 0, spot); return true;
            }
        }
        catch (Exception e) when (e is ElementNotAvailableException or InvalidOperationException or COMException or TimeoutException or ElementNotEnabledException) { return null; }
    }
}
