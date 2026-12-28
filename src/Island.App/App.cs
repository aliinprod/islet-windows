using System.IO;
using System.Windows;
using System.Windows.Threading;
using Island.App.Services;
using Island.App.Ui;
using Island.Core;

namespace Island.App;

sealed partial class App : Application
{
#if PROBE
    static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "test-data", Environment.GetEnvironmentVariable("ISLET_TEST") ?? Environment.ProcessId.ToString());
#else
    static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Islet");
#endif
    static string PrefsFile => Path.Combine(Folder, "settings.json");
    Preferences prefs = null!; Media media = null!; Sound sound = null!; ScreenGlass glass = null!; Watcher watcher = null!; Desktop desktop = null!; Calls calls = null!; IslandWindow island = null!; SettingsWindow? settings;
    FolderWatch? downloads, screenshots; readonly ClaudeLine claude = new(); bool keysFree = true;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--claude")) { ClaudeLine.PassOn(); return 0; }
        if (args.Contains("--goodbye")) return ClaudeLine.Turn(false) ? 0 : 1;
        if (args.Contains("--quit")) { Native.PostMessage(0xffff, Desktop.QuitMessage, 0, 0); return 0; }
#if PROBE
        string name = @"Local\Islet.Test." + Environment.ProcessId;
#else
        const string name = @"Local\Islet.Running";
#endif
        using var only = new Mutex(true, name, out bool isFirst);
        if (!isFirst) { Native.PostMessage(0xffff, Desktop.OpenMessage, 0, 0); return 0; }
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Note(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => { Note(e.Exception); e.SetObserved(); };
        return new App { ShutdownMode = ShutdownMode.OnExplicitShutdown }.Run();
    }

    static void Note(Exception? e)
    {
        try { Directory.CreateDirectory(Folder); var file = Path.Combine(Folder, "errors.log"); if (new FileInfo(file) is { Exists: true, Length: > 200_000 }) File.Delete(file); File.AppendAllText(file, $"{DateTime.Now:u} Islet {About.Version} {e}\n\n"); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        _ = Task.Run(YandexPlayer.Heal);
        DispatcherUnhandledException += (_, x) => { Note(x.Exception); x.Handled = true; };
        prefs = Preferences.Load(PrefsFile); media = new(Dispatcher); sound = new(Dispatcher); glass = new(); watcher = new(); desktop = new();
        island = new(prefs, media, sound, new LyricsFinder(), glass, watcher); MainWindow = island;
        island.SettingsAsked += OpenSettings; island.QuitAsked += Quit; island.PrefsChanged += PrefsChanged; island.SaveAsked += () => prefs.Save(PrefsFile); media.Seen += id => { prefs.Remember(id); prefs.Save(PrefsFile); };
        island.Show();
        watcher.Front += (full, max) => Dispatcher.BeginInvoke(() => island.Front(full, max)); watcher.Backdrop += light => Dispatcher.BeginInvoke(() => island.Backdrop(light)); watcher.Keyboard += (at, names, caps, byCaps) => Dispatcher.BeginInvoke(() => island.ShowKeyboard(at, names, caps, byCaps));
        desktop.Clicked += OpenSettings; desktop.SettingsAsked += OpenSettings; desktop.QuitAsked += Quit; desktop.MenuAsked += () => { Native.GetCursorPos(out var p); island.TrayMenu(p); }; desktop.PluggedIn += island.ShowPower; desktop.VolumeKey += VolumeKey;
        desktop.Locked += island.Locked; claude.Said += island.ClaudeSaid; claude.Start(Dispatcher); island.CelebrationChanged += () => settings?.Sync(); island.Weather.Changed += () => settings?.Sync();
        var settle = new Delay(); desktop.ScreenChanged += () => settle.Set(250, island.Place);
        sound.LevelChanged += () => { if (prefs.TakesVolumeKeys) island.ShowLevel(false); }; sound.OutputChanged += island.ShowOutput;
#if PROBE
        Probe.Start(this, island, media, prefs, sound, () => { OpenSettings(); return settings!; }, PrefsChanged); if (e.Args.Contains("--alone")) { ApplyServices(); watcher.Start(); return; }
#endif
        calls = new(Dispatcher); calls.Changed += island.CallChanged; ApplyServices(); watcher.Start(); _ = media.Start();
    }

    void ApplyServices()
    {
        keysFree = desktop.TakeVolumeKeys(prefs.TakesVolumeKeys); if (!keysFree) { desktop.TakeVolumeKeys(false); }
        Watch(ref downloads, prefs.CatchesDownloads, Shell.Downloads, island.Loads); Watch(ref screenshots, prefs.CatchesScreenshots, Shell.Screenshots);
    }
    void Watch(ref FolderWatch? now, bool on, string? folder, Action<IReadOnlyList<Loading>>? loads = null) { if (on == (now != null)) return; now?.Dispose(); now = on && folder != null ? new FolderWatch(folder, Dispatcher, island.Catch, loads).Start() : null; }

    void PrefsChanged() { prefs.Save(PrefsFile); ApplyServices(); island.ApplyPrefs(); settings?.Sync(); }
    void VolumeKey(int key)
    {
        if (key == 3) sound.IsMuted = !sound.IsMuted; else { double was = sound.Level; if (key == 1 && sound.IsMuted) sound.IsMuted = false; sound.Level = Math.Round((was + (key == 1 ? .02 : -.02)) * 50) / 50; if (key == 1 && was > .995) { island.ShowLevel(true); return; } }
        island.ShowLevel(false);
    }
    void OpenSettings()
    {
        if (settings == null) { settings = new(prefs, glass, island) { KeysFree = () => keysFree }; settings.Changed += PrefsChanged; settings.QuitAsked += Quit; settings.Closed += (_, _) => { settings = null; island.Tidy(); }; }
        settings.Open();
    }
    void Quit()
    {
        YandexPlayer.Heal(); prefs.Save(PrefsFile); MainWindow = null; settings?.Close(); island.Leave(Shutdown); }
    protected override void OnExit(ExitEventArgs e) { claude.Dispose(); calls?.Dispose(); downloads?.Dispose(); screenshots?.Dispose(); desktop.Dispose(); watcher.Dispose(); sound.Dispose(); glass.Dispose(); base.OnExit(e); }
}
