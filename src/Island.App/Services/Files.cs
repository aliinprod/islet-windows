using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Island.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace Island.App.Services;

static class Shell
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPicture { [PreserveSig] int GetImage(Size size, int flags, out nint bitmap); }
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IItem { [PreserveSig] int BindToHandler(nint c, in Guid h, in Guid i, out nint o); [PreserveSig] int GetParent(out IItem p); [PreserveSig] int GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name); }
    [StructLayout(LayoutKind.Sequential)] readonly struct Size(int w, int h) { readonly int w = w, h = h; }
    [StructLayout(LayoutKind.Sequential)] struct Dib { public int Type, W, H, Stride; public ushort Planes, Bits; public nint Data; public int HeaderSize, HeaderW, HeaderH; long a, b, c, d; long e, f, g; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, nint c, in Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object? item);
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, [MarshalAs(UnmanagedType.LPWStr)] out string? path);
    [DllImport("gdi32.dll")] static extern int GetObject(nint o, int size, out Dib into);

    public static string? Downloads => SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, 0, out var p) >= 0 ? p : null;
    public static string? Screenshots => SHGetKnownFolderPath(new Guid("b7bede81-df94-4682-a7d8-57a52620b86f"), 0, 0, out var p) >= 0 ? p : null;

    public static BitmapSource? Picture(string path, int size)
    {
        path = path.Replace('/', '\\');
        if (SHCreateItemFromParsingName(path, 0, new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), out var item) < 0 || item is not IPicture p || p.GetImage(new(size, size), 0, out var h) < 0) return null;
        try
        {
            if (GetObject(h, Marshal.SizeOf<Dib>(), out var d) == 0 || d.Data == 0 || d.Bits != 32) return null;
            var px = new byte[d.Stride * d.H]; Marshal.Copy(d.Data, px, 0, px.Length);
            if (d.HeaderH > 0) for (int y = 0; y < d.H / 2; y++) { var row = px.AsSpan(y * d.Stride, d.Stride).ToArray(); var other = px.AsSpan((d.H - 1 - y) * d.Stride, d.Stride); other.CopyTo(px.AsSpan(y * d.Stride)); row.CopyTo(other); }
            bool clear = true; for (int i = 3; i < px.Length && clear; i += 4) clear = px[i] == 0;
            var image = BitmapSource.Create(d.W, d.H, 96, 96, clear ? PixelFormats.Bgr32 : PixelFormats.Pbgra32, null, px, d.Stride); image.Freeze(); return image;
        }
        finally { Native.DeleteObject(h); }
    }

    public static (string Name, BitmapSource? Icon) App(string id)
    {
        var path = @"shell:AppsFolder\" + id; string? name = null;
        if (SHCreateItemFromParsingName(path, 0, new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), out var item) >= 0 && item is IItem i && i.GetDisplayName(0, out var n) >= 0) name = n;
        if (name == null) { name = Path.GetFileNameWithoutExtension(id.Split('!')[0]); if (name.Length > 0) name = char.ToUpperInvariant(name[0]) + name[1..]; return (name, null); }
        return (name, Picture(path, 84));
    }
}

sealed record Loading(string Path, string? Name, long Bytes);

sealed class FolderWatch(string folder, Dispatcher ui, Action<string> caught, Action<IReadOnlyList<Loading>>? loads = null) : IDisposable
{
    FileSystemWatcher? watcher;
    readonly HashSet<string> busy = [], coming = [];
    volatile bool ended;

    /// <summary>Tells about downloads that take longer than a moment.</summary>
    async void Follow(string path)
    {
        lock (coming) if (!coming.Add(path) || coming.Count > 1) return;
        await Task.Delay(1500); IReadOnlyList<Loading> now = [];
        do
        {
            string[] all; lock (coming) { coming.RemoveWhere(p => !File.Exists(p)); all = [.. coming]; } var was = now;
            now = [.. all.Select(p => new Loading(p, Downloading.NameOf(Path.GetFileName(p)), Size(p)))]; if (!now.SequenceEqual(was)) { var tell = now; _ = ui.BeginInvoke(() => loads!(tell)); }
            if (now.Count > 0) await Task.Delay(700);
        } while (now.Count > 0 && !ended);
        if (ended) _ = ui.BeginInvoke(() => loads!([])); else lock (coming) if (coming.Count > 0) { var again = coming.First(); coming.Remove(again); _ = Task.Run(() => Follow(again)); }
    }
    static long Size(string path) { try { using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); return f.Length; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return 0; } }

    public FolderWatch Start()
    {
        try
        {
            if (!Directory.Exists(folder)) return this;
            watcher = new(folder) { NotifyFilter = NotifyFilters.FileName, EnableRaisingEvents = true };
            watcher.Created += (_, e) => Take(e.FullPath); watcher.Renamed += (_, e) => Take(e.FullPath);
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { }
        return this;
    }

    async void Take(string path)
    {
        if (loads != null && Downloading.Is(path)) Follow(path);
        if (!CaughtFiles.IsFinished(Path.GetFileName(path))) return;
        lock (busy) if (!busy.Add(path)) return;
        try
        {
            for (int i = 0; i < 240; i++)
            {
                await Task.Delay(i == 0 ? 250 : 500);
                if (!File.Exists(path)) return;
                try { using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read); if (f.Length > 0) { _ = ui.BeginInvoke(() => caught(path)); return; } }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
        finally { lock (busy) busy.Remove(path); }
    }

    public void Dispose() { ended = true; watcher?.Dispose(); }
}

static class Sharing
{
    static string[] files = [];
    static readonly HashSet<nint> ready = [];

    public static bool Share(nint window, string[] paths)
    {
        files = paths;
        try
        {
            if (ready.Add(window)) DataTransferManagerInterop.GetForWindow(window).DataRequested += async (_, e) =>
            {
                var wait = e.Request.GetDeferral();
                try
                {
                    var items = new List<IStorageItem>();
                    foreach (var f in files) items.Add(Directory.Exists(f) ? await StorageFolder.GetFolderFromPathAsync(f) : await StorageFile.GetFileFromPathAsync(f));
                    e.Request.Data.Properties.Title = items.Count == 1 ? items[0].Name : $"{items.Count} files";
                    e.Request.Data.SetStorageItems(items);
                }
                catch (Exception x) when (x is IOException or UnauthorizedAccessException or COMException or ArgumentException) { e.Request.FailWithDisplayText("These files can't be shared."); }
                finally { wait.Complete(); }
            };
            Native.SetForegroundWindow(window);
            DataTransferManagerInterop.ShowShareUIForWindow(window);
            return true;
        }
        catch (Exception e) when (e is COMException or InvalidOperationException) { return false; }
    }
}
