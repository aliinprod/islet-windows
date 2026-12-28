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

    public const string App = "ru.yandex.desktop.music";
    static readonly SemaphoreSlim one = new(1);

    static async Task<T> Quietly<T>(T otherwise, Func<string, nint, T> work)
    {
        if (Program() is not { } program || !await one.WaitAsync(8000)) return otherwise;
        nint front = Native.GetForegroundWindow(); if (front != 0 && Native.IsIconic(front)) front = Topmost(); LockSetForegroundWindow(1);
        try { return await Task.Factory.StartNew(() => work(program, front), TaskCreationOptions.LongRunning); }
        finally { LockSetForegroundWindow(2); one.Release(); }
    }

    /// <param name="over">The window that has to stay above the player's.</param>
    /// <param name="plays">Whether it's heard by now.</param>
    public static Task<bool> Play(Found f, nint over, Func<bool> plays) => Quietly(false, (program, front) => Work(f, program, front, over, plays));

    /// <param name="wanted">What it's to become, or null to leave it as it is.</param>
    /// <returns>Whether the song that's on is liked, or null if that can't be seen.</returns>
    public static Task<bool?> Like(bool? wanted, nint over) => Quietly<bool?>(null, (program, front) => Work(wanted, program, front, over));

    /// <summary>The first window that someone could be working in.</summary>
    static nint Topmost()
    {
        nint found = 0; EnumWindows((h, _) => { if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || IsCloaked(h) || (Native.GetWindowLong(h, Native.ExStyle) & 0x8000080) != 0) return true; found = h; return false; }, 0); return found;
    }

    /// <summary>Its window isn't to take the keyboard from the one that had it.</summary>
    static bool GiveBack(nint window, nint front)
    {
        if (front == window || front == 0 || Native.GetForegroundWindow() != window) return true;
        uint mine = GetCurrentThreadId(), its = Native.GetWindowThreadProcessId(window, out _); LockSetForegroundWindow(2); SendInput(1, new byte[40], 40); AttachThreadInput(mine, its, true); Native.SetForegroundWindow(front); AttachThreadInput(mine, its, false); LockSetForegroundWindow(1);
#if PROBE
        Say($"it had the keyboard, given back {Native.GetForegroundWindow() != window}");
#endif
        return Native.GetForegroundWindow() != window;
    }

    /// <summary>A mouse event that does nothing. Windows lets only those who had the last input choose the window in front.</summary>
    [DllImport("user32.dll")] static extern uint SendInput(uint count, byte[] nothing, int size);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);

    /// <summary>The player's window while nobody sees it. It has no page as long as it's minimized or covered by others.</summary>
    sealed class Unseen : IDisposable
    {
        readonly nint window, front, over, above; readonly bool wasThere, wasSeen, wasSmall; bool raised;

        public Unseen(nint window, nint front, nint over, bool wasThere)
        {
            (this.window, this.front, this.over, this.wasThere) = (window, front, over, wasThere); wasSeen = wasThere && Native.IsWindowVisible(window); wasSmall = wasThere && Native.IsIconic(window);
            if (wasSeen && !wasSmall) for (above = GetWindow(window, 3); above != 0 && !(Native.IsWindowVisible(above) && !Native.IsIconic(above) && !IsCloaked(above)); above = GetWindow(above, 3)) { }
            Veil(window);
        }

        public void Restore() { if (!wasSeen || wasSmall) Native.ShowWindow(window, 4); }

        public nint Page()
        {
            GiveBack(window, front); if (Native.IsIconic(window) || !Native.IsWindowVisible(window)) return 0;
            if (!raised) { raised = true; Native.SetWindowPos(window, over, 0, 0, 0, 0, Keep); }
            return YandexPlayer.Page(window);
        }

        public void Dispose()
        {
            bool stays = GiveBack(window, front); if (raised) Native.SetWindowPos(window, -2, 0, 0, 0, 0, Keep);
            if (!stays) Native.ShowWindow(window, 6);
            else if (wasSeen && !wasSmall) { if (above != 0 && !IsTop(above) && Native.IsWindowVisible(above)) Native.SetWindowPos(window, above, 0, 0, 0, 0, Keep); }
            else if (wasThere && !wasSeen) Native.ShowWindow(window, 0); else Native.ShowWindow(window, 7);
            Unveil(window);
        }
    }

    static bool Work(Found f, string program, nint front, nint over, Func<bool> plays)
    {
        var w = Stopwatch.StartNew(); nint window = Window(program); bool wasThere = window != 0, again = false; int tries = 0; Unseen? unseen = wasThere ? new(window, front, over, true) : null;
        bool Send() { try { Process.Start(new ProcessStartInfo(program) { ArgumentList = { f.Link }, UseShellExecute = false })?.Dispose(); return true; } catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException) { return false; } }
        try
        {
            if (!Send()) return false;
            int until = wasThere ? 15000 : 40000;
            while (w.ElapsedMilliseconds < until)
            {
                if (!again && wasThere && tries == 0 && w.ElapsedMilliseconds > 3500) { again = true; Send(); }
                if (unseen == null) { window = Window(program); if (window == 0) { Thread.Sleep(10); continue; } unseen = new(window, front, over, false); }
                var page = unseen.Page(); if (page == 0) { Thread.Sleep(20); continue; }
                var look = Task.Run(() => Press(page, f)); if (!look.Wait((int)Math.Max(1, until - w.ElapsedMilliseconds))) return false;
                if (look.Result == null) { Thread.Sleep(90); continue; } if (look.Result == false) return true;
                double from = w.ElapsedMilliseconds; bool heard = false; while (!(heard = plays()) && w.ElapsedMilliseconds - from < 3500) { GiveBack(window, front); Thread.Sleep(30); }
#if PROBE
                Say($"pressed, heard {heard} after {w.ElapsedMilliseconds} ms, came to the front {Native.GetForegroundWindow() == window}");
#endif
                if (heard) return true; if (++tries == (wasThere ? 2 : 4)) return false;
            }
            return false;
        }
        finally { unseen?.Dispose(); }
    }

    static bool? Work(bool? wanted, string program, nint front, nint over)
    {
        var w = Stopwatch.StartNew(); nint window = Window(program); if (window == 0) return null;
        var unseen = Native.IsWindowVisible(window) && !Native.IsIconic(window) && Page(window) != 0 ? null : new Unseen(window, front, over, true); bool? liked = null;
        try
        {
            unseen?.Restore();
            while (liked == null && w.ElapsedMilliseconds < 7000)
            {
                var page = unseen?.Page() ?? Page(window); if (page == 0) { Thread.Sleep(20); continue; }
                var look = Task.Run(() => Heart(page, wanted)); if (!look.Wait(5000)) break; liked = look.Result; if (liked == null) Thread.Sleep(90);
            }
#if PROBE
            Say($"liked {liked?.ToString() ?? "unknown"}, wanted {wanted?.ToString() ?? "nothing"}, after {w.ElapsedMilliseconds} ms, had to be shown {unseen != null}, came to the front {Native.GetForegroundWindow() == window}");
#endif
            return liked;
        }
        finally { unseen?.Dispose(); }
    }

    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(nint h, uint what, in Guid kind, [MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible? found);
    [DllImport("user32.dll")] static extern nint GetAncestor(nint h, uint which);

    /// <summary>The app keeps its page empty for others until one of them has gone through the whole window around it.</summary>
    static bool IsAsleep(nint page, AutomationElement root)
    {
        if (root.FindFirst(TreeScope.Children, Automation.RawViewCondition) != null) return false; int n = 0;
        void Go(AutomationElement e) { foreach (AutomationElement c in e.FindAll(TreeScope.Children, Automation.RawViewCondition)) if (++n < 40) Go(c); }
        if (waking?.IsCompleted != false || Environment.TickCount64 - wakingFrom > 2500) { wakingFrom = Environment.TickCount64; waking = Task.Factory.StartNew(() => { try { Go(AutomationElement.FromHandle(GetAncestor(page, 2))); } catch (Exception e) when (IsGone(e)) { } }, TaskCreationOptions.LongRunning); }
#if PROBE
        if (waking.IsCompleted || Environment.TickCount64 - wakingFrom < 5) Say($"still asleep, asked again at {Environment.TickCount64 % 100000}");
#endif
        return true;
    }
    static Task? waking; static long wakingFrom;

    static Accessibility.IAccessible? Old(nint page) => AccessibleObjectFromWindow(page, 0xFFFFFFFC, typeof(Accessibility.IAccessible).GUID, out var a) == 0 ? a : null;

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
                var root = AutomationElement.FromHandle(page); if (IsAsleep(page, root)) return null; var at = root.TryGetCurrentPattern(ValuePattern.Pattern, out var v) ? ((ValuePattern)v).Current.Value : null;
#if PROBE
                if (at != null && !PlayButton.IsPage(at, f)) Say("still at " + at);
#endif
                if (at != null && !PlayButton.IsPage(at, f)) return null;
                var found = f.IsArtist || f.Place != null ? Heading(root, f) : Panel(root, f, 0);
#if PROBE
                Say($"looked at {asked} places in {w.ElapsedMilliseconds} ms, {(found == null ? "nothing yet" : $"button [{found.Cached.Name}]")}");
#endif
                if (found == null) return null; if (PlayButton.IsPause(found.Cached.Name)) return false; return Click(page, found, f.IsArtist ? 90 : 45) ? true : null;
            }
        }
        catch (Exception e) when (IsGone(e)) { return null; }
    }

    static bool IsGone(Exception e) => e is ElementNotAvailableException or InvalidOperationException or COMException or TimeoutException or ElementNotEnabledException;

    /// <param name="pace">How often to look whether it stands still.</param>
    static bool Click(nint page, AutomationElement e, int pace)
    {
        var b = e.Current.BoundingRectangle; for (int i = 0, still = 0; i < 20 && still < 2; i++) { Thread.Sleep(pace); var now = e.Current.BoundingRectangle; still = now == b ? still + 1 : 0; b = now; }
        if (e.Current.Name != e.Cached.Name || !e.Current.IsEnabled || b.IsEmpty || b.Width < 4 || !Native.GetWindowRect(page, out var r)) return false;
        int x = (int)(b.X + b.Width / 2) - r.Left, y = (int)(b.Y + b.Height / 2) - r.Top; if (x < 0 || y < 0 || x >= r.Width || y >= r.Height) return false;
        nint spot = (nint)(y << 16 | x); Native.PostMessage(page, 0x200, 0, spot); Thread.Sleep(30); Native.PostMessage(page, 0x201, 1, spot); Thread.Sleep(50); Native.PostMessage(page, 0x202, 0, spot); return true;
    }

    /// <summary>The bar with the song that's on is the last thing on the page.</summary>
    static AutomationElement? LikeButton(AutomationElement e, int deep)
    {
        if (deep > 12 || asked > 200) return null; var inside = Inside(e); int i = PlayButton.Heart(Read(inside)); if (i >= 0) return inside[i];
        for (i = inside.Count - 1; i >= 0; i--) if (Kind(inside[i]) == '.' && inside[i].Cached.ControlType != ControlType.List && LikeButton(inside[i], deep + 1) is { } found) return found;
        return null;
    }

    /// <summary>Only the old way tells whether a button is on. It names what a click would do as soon as it knows.</summary>
    static bool? IsOn(nint page, AutomationElement e)
    {
        var b = e.Current.BoundingRectangle; if (b.IsEmpty || Old(page) is not { } root) return null;
        try { return root.accHitTest((int)(b.X + b.Width / 2), (int)(b.Y + b.Height / 2)) is Accessibility.IAccessible a && a.accName[0] == e.Cached.Name && !string.IsNullOrEmpty(a.accDefaultAction[0]) && a.accState[0] is int state ? (state & 8) != 0 : null; }
        catch (Exception x) when (x is COMException or ArgumentException or NotImplementedException) { return null; }
    }

    static bool? Heart(nint page, bool? wanted)
    {
        asked = 0;
        try
        {
            var ask = new CacheRequest { AutomationElementMode = AutomationElementMode.Full, TreeFilter = Automation.RawViewCondition }; ask.Add(AutomationElement.NameProperty); ask.Add(AutomationElement.ControlTypeProperty); AutomationElement? e;
            using (ask.Activate()) { var root = AutomationElement.FromHandle(page); if (IsAsleep(page, root)) return null; e = LikeButton(root, 0); }
            if (e == null || IsOn(page, e) is not { } on) return null; if (wanted == null || wanted == on) return on; if (!Click(page, e, 45)) return null;
            for (int i = 0; i < 50 && IsOn(page, e) == on; i++) Thread.Sleep(40); return IsOn(page, e);
        }
        catch (Exception e) when (IsGone(e)) { return null; }
    }
}
