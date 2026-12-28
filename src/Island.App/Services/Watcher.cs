using System.Globalization;
using System.Text;
using Island.Core;

namespace Island.App.Services;

/// <summary>Follows the pointer, the window in front and the keyboard language. Never looks at which keys are pressed.</summary>
sealed class Watcher : IDisposable
{
    public event Action<Px, bool>? Moved;
    public event Action<bool, bool>? Front;
    public event Action<int, IReadOnlyList<string>, bool, bool>? Keyboard;
    public event Action<bool>? Backdrop;
    public Func<Px, bool>? IsNear;
    public volatile bool ReadsKeyboard, ReadsBackdrop;
    public Box Screen, Line;
#if PROBE
    public static Px? Pretend;
#endif
    readonly Thread thread;
    volatile bool ended;

    public Watcher() => thread = new(Work) { IsBackground = true, Name = "Watcher" };
    public void Start() => thread.Start();
    public void Dispose() { ended = true; thread.Join(500); }

    void Work()
    {
        Px was = new(-1, -1); bool wasNear = false, wasDragging = false; long slow = 0, front = 0, back = 0;
        nint layout = 0; bool? caps = null; (bool, bool)? state = null; bool? light = null;
        while (!ended)
        {
            Native.GetCursorPos(out var p);
#if PROBE
            if (Pretend is { } fake) p = fake;
#endif
            bool near = IsNear?.Invoke(p) ?? false, dragging = near && Native.GetAsyncKeyState(1) < 0 && Native.FindWindow("SysDragImage", null) is var d && d != 0 && Native.IsWindowVisible(d);
            if ((near || wasNear) && (p != was || dragging != wasDragging || near != wasNear)) Moved?.Invoke(p, dragging);
            was = p; wasNear = near; wasDragging = dragging;
            long now = Environment.TickCount64;
            if (now - slow > 90)
            {
                slow = now;
                if (ReadsKeyboard) ReadKeyboard(ref layout, ref caps); else (layout, caps) = (0, null);
            }
            if (now - front > 350)
            {
                front = now; var s = ReadFront();
                if (s != state) { state = s; Front?.Invoke(s.Item1, s.Item2); }
            }
            if (ReadsBackdrop && now - back > 1500)
            {
                back = now; var l = ReadLight(light ?? false);
                if (l != light) { light = l; Backdrop?.Invoke(l); }
            }
            Thread.Sleep(near ? 8 : 24);
        }
    }

    void ReadKeyboard(ref nint layout, ref bool? caps)
    {
        var window = Native.GetForegroundWindow(); if (window == 0) return;
        var now = Native.GetKeyboardLayout(Native.GetWindowThreadProcessId(window, out _));
        bool isCaps = (Native.GetKeyState(0x14) & 1) != 0;
        if (now == 0 || now == layout && isCaps == caps) return;
        bool first = layout == 0, byCaps = isCaps != caps; layout = now; caps = isCaps;
        if (first) return;
        var all = new nint[Math.Max(1, Native.GetKeyboardLayoutList(0, null))]; Native.GetKeyboardLayoutList(all.Length, all);
        var names = all.Select(Name).Distinct().ToList(); var name = Name(now);
        if (!names.Contains(name)) names.Add(name);
        Keyboard?.Invoke(names.IndexOf(name), names, isCaps, byCaps);
    }

    static string Name(nint layout)
    {
        try { return CultureInfo.GetCultureInfo((int)(layout & 0xffff)).TwoLetterISOLanguageName.ToUpperInvariant(); }
        catch (CultureNotFoundException) { return "??"; }
    }

    (bool IsFull, bool IsMaximized) ReadFront()
    {
        var h = Native.GetForegroundWindow();
        if (h == 0 || !Native.GetWindowRect(h, out var r) || !r.Meets(Screen)) return (false, false);
        var name = new StringBuilder(64); Native.GetClassName(h, name, 64);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow") return (false, false);
        bool covers = r.Left <= Screen.Left && r.Top <= Screen.Top && r.Right >= Screen.Right && r.Bottom >= Screen.Bottom, zoomed = Native.IsZoomed(h);
        return (covers && !zoomed, zoomed);
    }

    bool ReadLight(bool was)
    {
        nint screen = Native.GetDC(0), dc = Native.CreateCompatibleDC(screen), bmp = Native.CreateCompatibleBitmap(screen, 4, 1), old = Native.SelectObject(dc, bmp);
        Native.SetStretchBltMode(dc, 4);
        Native.StretchBlt(dc, 0, 0, 4, 1, screen, Line.Left, Line.Top, Line.Width, Line.Height, 0x00CC0020);
        double light = 0; for (int i = 0; i < 4; i++) { uint c = Native.GetPixel(dc, i, 0); light += new Rgb(c & 255, c >> 8 & 255, c >> 16 & 255).Light / 4; }
        Native.SelectObject(dc, old); Native.DeleteObject(bmp); Native.DeleteDC(dc); Native.ReleaseDC(0, screen);
        return was ? light >= .27 : light > .36;
    }
}
