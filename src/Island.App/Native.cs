using System.Runtime.InteropServices;
using System.Text;

namespace Island.App;

[StructLayout(LayoutKind.Sequential)] record struct Px(int X, int Y);
[StructLayout(LayoutKind.Sequential)]
record struct Box(int Left, int Top, int Right, int Bottom)
{
    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
    public readonly bool Meets(Box o) => Left < o.Right && o.Left < Right && Top < o.Bottom && o.Top < Bottom;
}

static class Native
{
    public const int ExStyle = -20, NoActivate = 0x08000000, ToolWindow = 0x80, Transparent = 0x20;
    [StructLayout(LayoutKind.Sequential)] public struct MonitorInfo { public int Size; public Box Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] public struct PowerStatus { public byte Line, Flag, Percent, Saver; public int Left, Full; }

    [StructLayout(LayoutKind.Sequential)] struct LastInput { public int Size; public uint At; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput l);
    [DllImport("wtsapi32.dll")] public static extern bool WTSRegisterSessionNotification(nint h, int what);
    /// <summary>For how many seconds nobody has touched the mouse or the keyboard.</summary>
    public static double Idle { get { var l = new LastInput { Size = 8 }; return GetLastInputInfo(ref l) ? unchecked((uint)Environment.TickCount - l.At) / 1000.0 : 0; } }
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Px p);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] public static extern short GetKeyState(int key);
    [DllImport("user32.dll")] public static extern int GetWindowLong(nint h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(nint h, int i, int v);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int t, uint flags);
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(nint h, uint affinity);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(uint id);
    [DllImport("user32.dll")] public static extern bool ShowWindow(nint h, int how);
    [DllImport("user32.dll")] public static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(nint h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint h, out Box r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(nint h, StringBuilder into, int max);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll")] public static extern nint GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")] public static extern int GetKeyboardLayoutList(int count, [Out] nint[]? into);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindow(string? cls, string? title);
    [DllImport("user32.dll")] public static extern nint MonitorFromPoint(Px p, uint flags);
    [DllImport("user32.dll")] public static extern nint MonitorFromWindow(nint h, uint flags);
    [DllImport("user32.dll")] public static extern bool GetMonitorInfo(nint m, ref MonitorInfo info);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(nint m, int kind, out uint x, out uint y);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(nint h, int id, uint mods, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] public static extern bool PostMessage(nint h, uint msg, nint w, nint l);
    [DllImport("user32.dll")] public static extern nint GetDC(nint h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(nint h, nint dc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint LoadImage(nint module, nint name, uint type, int w, int h, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern nint GetModuleHandle(string? name);
    [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out PowerStatus s);
    [DllImport("gdi32.dll")] public static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] public static extern nint CreateCompatibleBitmap(nint dc, int w, int h);
    [DllImport("gdi32.dll")] public static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] public static extern bool StretchBlt(nint to, int x, int y, int w, int h, nint from, int sx, int sy, int sw, int sh, uint op);
    [DllImport("gdi32.dll")] public static extern int SetStretchBltMode(nint dc, int mode);
    [DllImport("gdi32.dll")] public static extern uint GetPixel(nint dc, int x, int y);

    public static (Box Monitor, double Scale) MainScreen()
    {
        var m = MonitorFromPoint(default, 1);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfo(m, ref info);
        GetDpiForMonitor(m, 0, out var dpi, out _);
        return (info.Monitor, dpi == 0 ? 1 : dpi / 96.0);
    }
}
