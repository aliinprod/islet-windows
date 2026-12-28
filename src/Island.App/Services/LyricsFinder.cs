using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using Island.Core;

namespace Island.App.Services;

sealed class LyricsFinder
{
    readonly HttpClient http = new() { BaseAddress = new("https://lrclib.net/api/"), Timeout = TimeSpan.FromSeconds(15) };
    readonly Dictionary<string, LyricSheet?> found = [];

    public LyricsFinder() => http.DefaultRequestHeaders.UserAgent.ParseAdd("Islet/" + About.Version);

    public async Task<LyricSheet?> Find(Track track)
    {
        var (title, artist) = SongName.Clean(track.Title, track.Artist);
        if (!SongName.IsWorthLookingUp(title, artist, track.Length)) return null;
        var key = $"{artist}\n{title}\n{track.Length:0}";
        if (found.TryGetValue(key, out var known)) return known;
        try
        {
            string E(string s) => Uri.EscapeDataString(s);
            var length = Math.Round(track.Length).ToString(CultureInfo.InvariantCulture);
            LyricSheet? sheet = null;
            using (var exact = await http.GetAsync($"get?track_name={E(title)}&artist_name={E(artist)}&album_name={E(track.Album)}&duration={length}"))
                if (exact.IsSuccessStatusCode) sheet = Read(JsonDocument.Parse(await exact.Content.ReadAsStringAsync()).RootElement);
                else if (exact.StatusCode != HttpStatusCode.NotFound && exact.StatusCode != HttpStatusCode.BadRequest) return null;
            if (sheet == null)
            {
                using var search = await http.GetAsync($"search?track_name={E(title)}&artist_name={E(artist)}");
                if (!search.IsSuccessStatusCode) return null;
                sheet = JsonDocument.Parse(await search.Content.ReadAsStringAsync()).RootElement.EnumerateArray()
                    .Where(e => e.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number && Math.Abs(d.GetDouble() - track.Length) <= 4)
                    .OrderBy(e => Math.Abs(e.GetProperty("duration").GetDouble() - track.Length)).Select(Read).FirstOrDefault(s => s != null);
            }
            if (found.Count > 60) found.Clear();
            return found[key] = sheet;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException) { return null; }
    }

    static LyricSheet? Read(JsonElement e) => e.TryGetProperty("syncedLyrics", out var text) && text.ValueKind == JsonValueKind.String ? LyricSheet.Parse(text.GetString()) : null;
}
