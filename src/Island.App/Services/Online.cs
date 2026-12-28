using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Island.Core;

namespace Island.App.Services;

/// <summary>The one way out to the internet. Names nobody and keeps no cookies.</summary>
static class Web
{
    static readonly HttpClient http = Make();
    static HttpClient Make()
    {
        var h = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10), PooledConnectionIdleTimeout = TimeSpan.FromSeconds(40), AutomaticDecompression = System.Net.DecompressionMethods.All, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(12) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Islet/" + About.Version); return h;
    }
    public static Task<string> Text(string address, CancellationToken end = default) => http.GetStringAsync(address, end);
    public static Task<byte[]> Data(string address, CancellationToken end) => http.GetByteArrayAsync(address, end);
    public static Task<HttpResponseMessage> Ask(string address) => http.GetAsync(address);
}

/// <summary>The weather outside, from Open-Meteo. It's only told roughly where to look, and only while the switch is on.</summary>
sealed class WeatherStation
{
    readonly DispatcherTimer timer; string? city; bool isOn; int turn; Place? place;
    public Weather? Now { get; private set; }
    public string? Where { get; private set; }
    public string? Trouble { get; private set; }
    public event Action? Changed;

    public WeatherStation(Dispatcher ui) { timer = new(DispatcherPriority.Background, ui); timer.Tick += (_, _) => _ = Look(); }

    public static string? Guess => TimeZoneInfo.Local.HasIanaId ? Place.CityOf(TimeZoneInfo.Local.Id) : TimeZoneInfo.TryConvertWindowsIdToIanaId(TimeZoneInfo.Local.Id, RegionInfo.CurrentRegion.TwoLetterISORegionName, out var id) ? Place.CityOf(id) : null;
    public static bool IsFahrenheit => RegionInfo.CurrentRegion.TwoLetterISORegionName is "US" or "BS" or "BZ" or "KY" or "PW" or "LR";

    public void Set(bool on, string? chosen)
    {
        chosen = string.IsNullOrWhiteSpace(chosen) ? Guess : chosen.Trim(); if (on == isOn && chosen == city) return; isOn = on; city = chosen; place = null; Now = null; Trouble = null; Where = null; turn++; timer.Stop(); Changed?.Invoke(); if (on) _ = Look();
    }

    async Task Look()
    {
        int mine = turn; timer.Stop(); if (city == null) { Trouble = "Type the name of a city."; Changed?.Invoke(); return; }
        Weather? now = null; string? trouble = null; var at = place;
        try
        {
            if (at == null) { at = Place.Read(await Web.Text($"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(city)}&count=1&language=en&format=json")); if (at == null) trouble = "No city by that name."; }
            if (at != null) { now = Weather.Read(await Web.Text(FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={at.Latitude:0.0}&longitude={at.Longitude:0.0}&current=temperature_2m,weather_code,is_day"))); if (now == null) trouble = "Open-Meteo gave no answer."; }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { trouble = "Can't reach open-meteo.com."; }
        if (mine != turn) return; place = at; Where = at?.Name; Trouble = trouble; if (now != null || at == null) Now = now; Changed?.Invoke();
        if (trouble != null && at == null && trouble.StartsWith("No ")) return; timer.Interval = TimeSpan.FromMinutes(now != null ? 20 : 2); timer.Start();
    }
}

/// <summary>Looks songs and artists up in Yandex Music. That takes no account.</summary>
sealed class SongSearch
{
    public const int Most = 4;

    static readonly Lazy<bool> isThere = new(() => { using var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("yandexmusic"); return k != null; });
    public static bool IsThere => isThere.Value;

    /// <returns>Null if Yandex Music can't be reached.</returns>
    public async Task<List<Found>?> Look(string words, CancellationToken end)
    {
        try
        {
            var all = Found.Read(await Web.Text($"https://api.music.yandex.net/search/instant/mixed?text={Uri.EscapeDataString(words)}&type=artist,track&page=0&pageSize={2 * Most}", end)); if (all == null) return null;
            if (all.Count == 0 || !all[0].IsArtist) return [.. all.Where(f => !f.IsArtist).Take(Most)];
            var songs = Found.ReadSongs(await Web.Text($"https://api.music.yandex.net/artists/{all[0].Id}/tracks?page=0&page-size={Most - 1}", end)); return [all[0], .. (songs ?? []).Take(Most - 1)];
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { return null; }
    }

    public async Task<BitmapSource?> Cover(string address, CancellationToken end)
    {
        try { var data = await Web.Data(address, end); var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 80; b.StreamSource = new MemoryStream(data); b.EndInit(); b.Freeze(); return b; }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or NotSupportedException or IOException) { return null; }
    }
}
