using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace Island.App.Services;

sealed record Track(string Title, string Artist, string Album, double Length, string App);

sealed class Media(Dispatcher ui)
{
    GlobalSystemMediaTransportControlsSessionManager? manager;
    readonly Dictionary<Session, bool> known = [];
    Session? session;
    string? only;
    int turn;
    double at, rate = 1;
    long since;

    public event Action? Changed;
    public event Action? CoverChanged;
    /// <summary>Somebody jumped to another place in the song.</summary>
    public event Action? Moved;
    public event Action<string>? Seen;
    public Track? Track { get; private set; }
    public BitmapSource? Cover { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool CanSeek { get; private set; }

    public string? Only { get => only; set { only = value; Choose(); } }

    public double Position
    {
        get
        {
            double p = at + (IsPlaying ? (Stopwatch.GetTimestamp() - since) / (double)Stopwatch.Frequency * rate : 0);
            return Track is { Length: > 0 } t ? Math.Clamp(p, 0, t.Length) : Math.Max(0, p);
        }
    }

    public async Task Start()
    {
        try
        {
            manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            manager.SessionsChanged += (_, _) => ui.BeginInvoke(Choose);
            manager.CurrentSessionChanged += (_, _) => ui.BeginInvoke(Choose);
            Choose();
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException) { }
    }

    static bool Plays(Session s) { try { return s.GetPlaybackInfo()?.PlaybackStatus == Status.Playing; } catch (Exception) { return false; } }

    void Choose()
    {
        if (manager == null) return;
        try
        {
            var all = manager.GetSessions().ToList();
            foreach (var s in all)
                if (known.TryAdd(s, true))
                {
                    s.PlaybackInfoChanged += (_, _) => ui.BeginInvoke(() => { Choose(); if (s == session) ReadState(); });
                    s.MediaPropertiesChanged += (_, _) => ui.BeginInvoke(() => { if (s == session) _ = ReadTrack(); });
                    s.TimelinePropertiesChanged += (_, _) => ui.BeginInvoke(() => { if (s == session) ReadTime(); });
                    Seen?.Invoke(s.SourceAppUserModelId);
                }
            foreach (var gone in known.Keys.Where(k => !all.Contains(k)).ToList()) known.Remove(gone);
            var mine = all.Where(s => only == null || s.SourceAppUserModelId == only).ToList();
            var current = manager.GetCurrentSession();
            var pick = session != null && mine.Contains(session) && Plays(session) ? session
                : mine.FirstOrDefault(Plays) ?? (session != null && mine.Contains(session) ? session : mine.FirstOrDefault(s => s == current) ?? mine.FirstOrDefault());
            if (pick == session && (pick != null || Track == null)) return;
            session = pick;
            if (pick == null) { turn++; Track = null; Cover = null; IsPlaying = false; Changed?.Invoke(); CoverChanged?.Invoke(); return; }
            _ = ReadTrack();
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidCastException) { }
    }

    void ReadState()
    {
        if (session == null) return;
        try
        {
            var info = session.GetPlaybackInfo(); if (info == null) return;
            double p = Position; bool plays = info.PlaybackStatus == Status.Playing;
            CanSeek = info.Controls?.IsPlaybackPositionEnabled == true;
            if (plays != IsPlaying) { at = p; since = Stopwatch.GetTimestamp(); IsPlaying = plays; }
            rate = info.PlaybackRate ?? 1;
            ReadTime();
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException) { }
        Changed?.Invoke();
    }

    void ReadTime()
    {
        if (session == null) return;
        try
        {
            var line = session.GetTimelineProperties(); if (line == null) return;
            double length = (line.EndTime - line.StartTime).TotalSeconds, age = (DateTimeOffset.Now - line.LastUpdatedTime).TotalSeconds;
            if (length > 0 || line.Position > TimeSpan.Zero)
            {
                MoveTo(line.Position.TotalSeconds + (IsPlaying && age is > 0 and < 36000 ? age * rate : 0));
            }
            if (Track != null && length > 0 && Math.Abs(length - Track.Length) > .5) { Track = Track with { Length = length }; Changed?.Invoke(); }
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException) { }
    }

    void MoveTo(double seconds) { bool far = Math.Abs(seconds - Position) > 1.2; at = seconds; since = Stopwatch.GetTimestamp(); if (far) Moved?.Invoke(); }

    async Task ReadTrack()
    {
        var s = session; if (s == null) return;
        int mine = ++turn;
        try
        {
            var p = await s.TryGetMediaPropertiesAsync();
            if (mine != turn || p == null) return;
            var title = p.Title?.Trim() ?? ""; var artist = (string.IsNullOrWhiteSpace(p.Artist) ? p.AlbumArtist : p.Artist)?.Trim() ?? "";
            if (title.Length == 0) { if (Track != null) { Track = null; Cover = null; Changed?.Invoke(); CoverChanged?.Invoke(); } return; }
            bool isNew = Track == null || Track.Title != title || Track.Artist != artist || Track.App != s.SourceAppUserModelId;
            if (isNew) { at = 0; since = Stopwatch.GetTimestamp(); }
            Track = new(title, artist, p.AlbumTitle?.Trim() ?? "", isNew ? 0 : Track!.Length, s.SourceAppUserModelId);
            ReadState();
            BitmapSource? cover = null;
            if (p.Thumbnail != null)
                try
                {
                    using var stream = await p.Thumbnail.OpenReadAsync(); using var memory = new MemoryStream();
                    await stream.AsStreamForRead().CopyToAsync(memory); memory.Position = 0;
                    var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.DecodePixelHeight = 200; image.StreamSource = memory; image.EndInit(); image.Freeze(); cover = image;
                }
                catch (Exception e) when (e is System.Runtime.InteropServices.COMException or NotSupportedException or IOException or FileFormatException or ArgumentException) { }
            if (mine != turn) return;
            if (cover != null || isNew) { Cover = cover; CoverChanged?.Invoke(); }
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or ObjectDisposedException) { }
    }

    static async void Ask(Func<Windows.Foundation.IAsyncOperation<bool>> what) { try { await what(); } catch (Exception e) when (e is System.Runtime.InteropServices.COMException or ObjectDisposedException) { } }
    public void Toggle() { if (session is { } s) Ask(() => s.TryTogglePlayPauseAsync()); }
    public void Next() { if (session is { } s) Ask(() => s.TrySkipNextAsync()); }
    public void Previous() { if (session is { } s) Ask(() => s.TrySkipPreviousAsync()); }
    public void Seek(double seconds)
    {
        at = seconds; since = Stopwatch.GetTimestamp();
        if (session is { } s) Ask(() => s.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(seconds).Ticks));
    }

#if PROBE
    public void Jump(double seconds) => MoveTo(seconds);
    public void Pretend(Track? track, bool plays, double position)
    {
        manager = null; session = null; turn++; Track = track; IsPlaying = plays; at = position; since = Stopwatch.GetTimestamp(); CanSeek = true; Changed?.Invoke(); CoverChanged?.Invoke();
    }
#endif
}
