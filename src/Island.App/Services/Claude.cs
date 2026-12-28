using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using Island.Core;

namespace Island.App.Services;

/// <summary>Claude Code runs "Islet.exe --claude" when it is done or needs an answer. That copy passes the note on and ends.</summary>
sealed class ClaudeLine : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Entry { public int Size, A; public uint Id; public nint B; public uint C, D, Parent; public int E; public uint F; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File; }
    [DllImport("kernel32.dll")] static extern nint CreateToolhelp32Snapshot(uint what, uint id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32First(nint all, ref Entry e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32Next(nint all, ref Entry e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
#if PROBE
    static string Pipe => "Islet.Test.Claude";
    public static string Settings = Path.Combine(AppContext.BaseDirectory, "test-data", "claude", "settings.json");
#else
    static string Pipe => "Islet.Claude";
    static string Settings => Path.Combine(Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } own ? own : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude"), "settings.json");
#endif
    readonly CancellationTokenSource end = new();
    public event Action<ClaudeNote, uint[]>? Said;

    public static bool IsThere => Directory.Exists(Path.GetDirectoryName(Settings));
    static string? Read() => File.Exists(Settings) ? File.ReadAllText(Settings) : null;
    public static bool IsOn { get { try { return ClaudeHooks.AreIn(Read(), Environment.ProcessPath!); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; } } }

    /// <returns>False if the settings had to stay as they were.</returns>
    public static bool Turn(bool on)
    {
        try
        {
            var was = Read(); if (!on && was?.Contains("Islet.exe", StringComparison.OrdinalIgnoreCase) != true) return true; var now = ClaudeHooks.Change(was, Environment.ProcessPath!, on); if (now == null) return false;
            if (was != null) File.Copy(Settings, Settings + ".islet-backup", true); File.WriteAllText(Settings + ".islet-new", now); File.Move(Settings + ".islet-new", Settings, true); return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    static List<uint> Parents()
    {
        var parent = new Dictionary<uint, uint>(); nint all = CreateToolhelp32Snapshot(2, 0); var e = new Entry { Size = Marshal.SizeOf<Entry>() };
        for (bool more = Process32First(all, ref e); more; more = Process32Next(all, ref e)) parent[e.Id] = e.Parent; CloseHandle(all);
        var chain = new List<uint>(); uint at = (uint)Environment.ProcessId; while (chain.Count < 24 && parent.TryGetValue(at, out var p) && p > 4 && !chain.Contains(p)) { chain.Add(p); at = p; } return chain;
    }

    public static void PassOn()
    {
        try
        {
            using var from = Console.OpenStandardInput(); using var reader = new StreamReader(from, new UTF8Encoding(false)); var text = reader.ReadToEnd();
            using var to = new NamedPipeClientStream(".", Pipe, PipeDirection.Out, PipeOptions.CurrentUserOnly); to.Connect(400); using var writer = new StreamWriter(to, new UTF8Encoding(false)); writer.Write(string.Join(' ', Parents()) + "\n" + text);
        }
        catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException) { }
    }

    public void Start(Dispatcher ui) => _ = Task.Run(async () =>
    {
        while (!end.IsCancellationRequested)
            try
            {
                using var line = new NamedPipeServerStream(Pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly); await line.WaitForConnectionAsync(end.Token);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(end.Token); limit.CancelAfter(4000); var buffer = new byte[8192]; var all = new MemoryStream(); int n;
                while ((n = await line.ReadAsync(buffer, limit.Token)) > 0) { all.Write(buffer, 0, n); if (all.Length > 4_000_000) break; }
                var text = Encoding.UTF8.GetString(all.ToArray()); int cut = text.IndexOf('\n'); if (cut < 0 || ClaudeNote.Read(text[(cut + 1)..]) is not { } note) continue;
                uint[] ids = [.. text[..cut].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => uint.TryParse(s, out var id) ? id : 0).Where(id => id != 0)]; _ = ui.BeginInvoke(() => Said?.Invoke(note, ids));
            }
            catch (OperationCanceledException) { }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { try { await Task.Delay(3000, end.Token); } catch (OperationCanceledException) { } }
    });

    public static bool IsInFront(uint[] ids) { Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out var id); return ids.Contains(id); }
    public static void BringForward(uint[] ids)
    {
        foreach (var id in ids)
            try { using var p = Process.GetProcessById((int)id); if (p.ProcessName == "explorer" || p.MainWindowHandle is var h && h == 0) continue; if (Native.IsIconic(h)) Native.ShowWindow(h, 9); Native.SetForegroundWindow(h); return; }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
    }
    public void Dispose() => end.Cancel();
}
