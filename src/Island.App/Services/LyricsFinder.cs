using System.Globalization;
using System.Net;
using System.Net.Http;

using Island.Core;

namespace Island.App.Services;

sealed class LyricsFinder
{
    readonly HttpClient http = new() { BaseAddress = new("https://lrclib.net/api/"), Timeout = TimeSpan.FromSeconds(15) };
    readonly Dictionary<string, LyricSheet?> found = [];

    public LyricsFinder() => http.DefaultRequestHeaders.UserAgent.ParseAdd("Islet/" + About.Version);

#if PROBE
    public static int Breaks;
#endif

    /// <returns>Whether there was an answer, and the lyrics if the song has any.</returns>
    public async Task<(bool Answered, LyricSheet? Sheet)> Find(Track track)
    {
        var (title, artist) = SongName.Clean(track.Title, track.Artist);
        if (!SongName.IsWorthLookingUp(title, artist, track.Length)) return (true, null);
        var key = $"{artist}\n{title}\n{track.Length:0}";
        if (found.TryGetValue(key, out var known)) return (true, known);
#if PROBE
        Console.WriteLine($"asks for the lyrics of {title}, {(Breaks > 0 ? "no network" : "network")}"); if (Breaks-- > 0) return (false, null);
#endif
        try
        {
            string E(string s) => Uri.EscapeDataString(s);
            var length = Math.Round(track.Length).ToString(CultureInfo.InvariantCulture);
            LyricSheet? sheet = null;
            using (var exact = await http.GetAsync($"get?track_name={E(title)}&artist_name={E(artist)}&album_name={E(track.Album)}&duration={length}"))
                if (exact.IsSuccessStatusCode) sheet = LyricSheet.FromSong(await exact.Content.ReadAsStringAsync());
                else if (exact.StatusCode != HttpStatusCode.NotFound && exact.StatusCode != HttpStatusCode.BadRequest) return (false, null);
            if (sheet == null)
            {
                using var search = await http.GetAsync($"search?track_name={E(title)}&artist_name={E(artist)}");
                if (!search.IsSuccessStatusCode) return (false, null);
                sheet = LyricSheet.FromSearch(await search.Content.ReadAsStringAsync(), track.Length);
            }
            if (found.Count > 60) found.Clear();
            found[key] = sheet; return (true, sheet);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return (false, null); }
    }
}
