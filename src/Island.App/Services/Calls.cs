using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Island.Core;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Island.App.Services;

/// <summary>A call is when a calling app or a browser has held the microphone for a few seconds.</summary>
sealed class Calls : IDisposable
{
#if PROBE
    const string Store = @"Software\IsletTest\microphone";
#else
    const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
#endif
    [DllImport("advapi32.dll")] static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key, bool subtree, uint filter, SafeWaitHandle done, bool async);
    readonly ManualResetEvent end = new(false);
    readonly Thread thread;
    string? shown;

    public event Action<string?>? Changed;

    public Calls(Dispatcher ui)
    {
        thread = new(() =>
        {
            using var key = Registry.CurrentUser.OpenSubKey(Store); if (key == null) return;
            using var changed = new AutoResetEvent(false); string? heard = null; long since = 0;
            while (true)
            {
                RegNotifyChangeKeyValue(key.Handle, true, 1 | 4, changed.SafeWaitHandle, true);
                var app = Using(key);
                if (app != heard) { heard = app; since = Environment.TickCount64; }
                bool waits = heard != null && heard != shown && Environment.TickCount64 - since < 4000;
                if (!waits && heard != shown) { shown = heard; var now = heard; ui.BeginInvoke(() => Changed?.Invoke(now)); }
                if (WaitHandle.WaitAny([end, changed], waits ? 500 : Timeout.Infinite) == 0) return;
            }
        }) { IsBackground = true, Name = "Calls" };
        thread.Start();
    }

    static string? Using(RegistryKey store)
    {
        string? In(RegistryKey k)
        {
            foreach (var name in k.GetSubKeyNames())
            {
                if (name == "NonPackaged") continue;
                using var app = k.OpenSubKey(name);
                if (app?.GetValue("LastUsedTimeStop") is long stop && stop == 0 && app.GetValue("LastUsedTimeStart") is long start && start != 0 && CallApps.NameOf(name) is { } known) return known;
            }
            return null;
        }
        using var plain = store.OpenSubKey("NonPackaged");
        return In(store) ?? (plain == null ? null : In(plain));
    }

    public static void BringForward(string app)
    {
        foreach (var p in Process.GetProcesses())
            using (p)
                if (CallApps.NameOf(p.ProcessName) == app && p.MainWindowHandle is var h && h != 0) { if (Native.IsIconic(h)) Native.ShowWindow(h, 9); Native.SetForegroundWindow(h); return; }
    }

    public void Dispose() => end.Set();
}
