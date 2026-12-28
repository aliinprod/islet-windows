using System.Runtime.InteropServices;
using System.Windows.Interop;
using Microsoft.Win32;

namespace Island.App.Services;

static class Startup
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    static string Line => $"\"{Environment.ProcessPath}\"";

    /// <summary>Task Manager can switch a startup app off as well. It leaves the app in the list and puts an odd number here.</summary>
    static bool IsHeldBack { get { using var k = Registry.CurrentUser.OpenSubKey(Approved); return k?.GetValue("Islet") is byte[] { Length: > 0 } b && (b[0] & 1) == 1; } }

    public static bool IsOn
    {
        get { using var k = Registry.CurrentUser.OpenSubKey(Run); return k?.GetValue("Islet") is string line && line.Equals(Line, StringComparison.OrdinalIgnoreCase) && !IsHeldBack; }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(Run);
            if (!value) { k.DeleteValue("Islet", false); return; }
            k.SetValue("Islet", Line); if (IsHeldBack) { using var held = Registry.CurrentUser.OpenSubKey(Approved, true); held?.DeleteValue("Islet", false); }
        }
    }
}

/// <summary>The tray icon, the volume keys, and the messages Windows sends to apps.</summary>
sealed class Desktop : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Icon
    {
        public int Size; public nint Window; public uint Id, Flags, Message; public nint Image;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle; public uint InfoFlags; public Guid Guid; public nint BalloonIcon;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(uint what, ref Icon icon);
    const uint TrayMessage = 0x8001; public static readonly uint OpenMessage = Native.RegisterWindowMessage("Islet.OpenSettings");
#if PROBE
    public static readonly uint QuitMessage = Native.RegisterWindowMessage("Islet.Test.Quit");
#else
    public static readonly uint QuitMessage = Native.RegisterWindowMessage("Islet.Quit");
#endif
    static readonly uint TaskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    static readonly uint[] Keys = [0xAF, 0xAE, 0xAD];
    readonly HwndSource window;
    Icon icon;
    bool hasKeys, wasCharging;

    public event Action? Clicked, MenuAsked, SettingsAsked, ScreenChanged, QuitAsked;
    public event Action<int>? VolumeKey;
    public event Action<int>? PluggedIn;
    /// <summary>True when the PC is locked, false when somebody is back.</summary>
    public event Action<bool>? Locked;

    public Desktop()
    {
        window = new(new HwndSourceParameters("Islet") { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = Native.ToolWindow });
        window.AddHook(Listen);
        icon = new() { Size = Marshal.SizeOf<Icon>(), Window = window.Handle, Id = 1, Flags = 7, Message = TrayMessage, Tip = "Islet", Info = "", InfoTitle = "", Image = Native.LoadImage(Native.GetModuleHandle(null), 32512, 1, 0, 0, 0x40) };
        Shell_NotifyIcon(0, ref icon);
        wasCharging = IsCharging(out _); Native.WTSRegisterSessionNotification(window.Handle, 0);
    }

    static bool IsCharging(out int percent) { Native.GetSystemPowerStatus(out var s); percent = s.Percent; return s.Flag != 255 && (s.Flag & 128) == 0 && s.Line == 1 && s.Percent <= 100; }

    public bool TakeVolumeKeys(bool take)
    {
        if (take == hasKeys) return true;
        bool all = true;
        for (int i = 0; i < Keys.Length; i++) if (take) all &= Native.RegisterHotKey(window.Handle, i + 1, 0, Keys[i]); else Native.UnregisterHotKey(window.Handle, i + 1);
        hasKeys = take; return all;
    }

    nint Listen(nint h, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == TrayMessage) { int what = (int)(l & 0xffff); if (what == 0x202) Clicked?.Invoke(); else if (what == 0x205) MenuAsked?.Invoke(); }
        else if (msg == 0x312) VolumeKey?.Invoke((int)w);
        else if (msg == 0x7E || msg == 0x1A) ScreenChanged?.Invoke();
        else if (msg == 0x218 && w == 10) { bool now = IsCharging(out var p); if (now && !wasCharging) PluggedIn?.Invoke(p); wasCharging = now; }
        else if (msg == 0x2B1 && (w == 7 || w == 8)) Locked?.Invoke(w == 7);
        else if (msg == OpenMessage) SettingsAsked?.Invoke();
        else if (msg == QuitMessage) QuitAsked?.Invoke();
        else if (msg == TaskbarCreated) Shell_NotifyIcon(0, ref icon);
        return 0;
    }

    public void Dispose() { TakeVolumeKeys(false); Shell_NotifyIcon(2, ref icon); window.Dispose(); }
}
