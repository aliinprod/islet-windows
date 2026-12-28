using System.Globalization;
using System.Text.Json;

namespace Island.Core;

public enum Sky { Clear, Partly, Cloudy, Fog, Rain, Snow, Storm }

public sealed record Weather(double Celsius, Sky Sky, bool IsDay)
{
    public static Sky SkyOf(int code) => code switch { 0 or 1 => Sky.Clear, 2 => Sky.Partly, 3 => Sky.Cloudy, 45 or 48 => Sky.Fog, (>= 71 and <= 77) or 85 or 86 => Sky.Snow, >= 95 => Sky.Storm, >= 51 => Sky.Rain, _ => Sky.Cloudy };
    public string Text(bool fahrenheit) { double t = Math.Round(fahrenheit ? Celsius * 9 / 5 + 32 : Celsius, MidpointRounding.AwayFromZero); return (t == 0 ? "0" : t.ToString("0", CultureInfo.InvariantCulture).Replace('-', '−')) + "°"; }

    public static Weather? Read(string json)
    {
        try { var now = JsonDocument.Parse(json).RootElement.GetProperty("current"); return new(now.GetProperty("temperature_2m").GetDouble(), SkyOf(now.GetProperty("weather_code").GetInt32()), now.GetProperty("is_day").GetInt32() == 1); }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { return null; }
    }
}

public sealed record Place(string Name, double Latitude, double Longitude)
{
    /// <summary>"Asia/Tashkent" is as good a guess as any without asking where somebody is.</summary>
    public static string? CityOf(string zone) => zone.Contains('/') && !zone.StartsWith("Etc/") ? zone[(zone.LastIndexOf('/') + 1)..].Replace('_', ' ') : null;

    public static Place? Read(string json)
    {
        try
        {
            if (!JsonDocument.Parse(json).RootElement.TryGetProperty("results", out var all) || all.GetArrayLength() == 0) return null;
            var p = all[0]; return new(p.GetProperty("name").GetString() ?? "", p.GetProperty("latitude").GetDouble(), p.GetProperty("longitude").GetDouble());
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }
}

/// <summary>A song or an artist that Yandex Music knows.</summary>
public sealed record Found(bool IsArtist, string Id, string? Album, string Title, string Detail, string? Cover)
{
    /// <summary>Two that are always there.</summary>
    public static readonly Found Favorites = new(false, "favorites", null, "My Favorites", "Yandex Music", null) { Place = "mymusic/favorite_tracks" }, Vibe = new(false, "vibe", null, "My Vibe", "Yandex Music", null) { Place = "/" };
    /// <summary>The page it's on, if it's neither a song nor an artist.</summary>
    public string? Place { get; init; }
    public string Link => Place != null ? $"yandexmusic://{Place}" : IsArtist ? $"yandexmusic://artist/{Id}" : Album != null ? $"yandexmusic://album/{Album}/track/{Id}" : $"yandexmusic://track/{Id}";
    /// <summary>Its title alone, without which version it is.</summary>
    public string Name { get; init; } = Title;
    static bool IsNumber(string? s) => s is { Length: > 0 } && s.All(char.IsAsciiDigit);
    static string? Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Number ? v.GetRawText() : null : null;
    static string? Picture(string? at) => at is { Length: > 0 } ? "https://" + at.Replace("%%", "100x100") : null;

    static Found? Song(JsonElement t)
    {
        var id = Text(t, "id"); var name = Text(t, "title"); if (!IsNumber(id) || name == null || t.TryGetProperty("available", out var a) && a.ValueKind == JsonValueKind.False) return null;
        var album = t.TryGetProperty("albums", out var all) && all.ValueKind == JsonValueKind.Array && all.GetArrayLength() > 0 ? Text(all[0], "id") : null;
        var by = t.TryGetProperty("artists", out var who) && who.ValueKind == JsonValueKind.Array ? string.Join(", ", who.EnumerateArray().Select(x => Text(x, "name")).Where(x => x != null)) : "";
        return new(false, id!, IsNumber(album) ? album : null, Text(t, "version") is { Length: > 0 } v ? $"{name} ({v})" : name, by, Picture(Text(t, "coverUri"))) { Name = name };
    }

    /// <returns>Best first, or null if it isn't an answer.</returns>
    public static List<Found>? Read(string json)
    {
        try
        {
            var list = new List<Found>();
            foreach (var r in JsonDocument.Parse(json).RootElement.GetProperty("result").GetProperty("results").EnumerateArray())
            {
                Found? f = null;
                if (r.TryGetProperty("artist", out var a)) { var id = Text(a, "id"); if (IsNumber(id) && Text(a, "name") is { } name) f = new(true, id!, null, name, "Artist", a.TryGetProperty("cover", out var c) && c.ValueKind == JsonValueKind.Object ? Picture(Text(c, "uri")) : null); }
                else if (r.TryGetProperty("track", out var t)) f = Song(t);
                if (f != null && !list.Any(x => x.IsArtist == f.IsArtist && x.Id == f.Id)) list.Add(f);
            }
            return list;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    public static List<Found>? ReadSongs(string json)
    {
        try { return [.. JsonDocument.Parse(json).RootElement.GetProperty("result").GetProperty("tracks").EnumerateArray().Select(Song).OfType<Found>()]; }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }
}

/// <summary>A file that a browser is still writing.</summary>
public static class Downloading
{
    static readonly string[] Ends = [".crdownload", ".opdownload", ".part", ".partial"];
    public static bool Is(string name) => Ends.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase));
    /// <summary>What it will be called, unless the browser hasn't said yet.</summary>
    public static string? NameOf(string file)
    {
        var name = Ends.FirstOrDefault(e => file.EndsWith(e, StringComparison.OrdinalIgnoreCase)) is { } end ? file[..^end.Length] : file;
        return name.StartsWith("Unconfirmed ", StringComparison.Ordinal) || !name.Contains('.') ? null : name;
    }
}
