using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Island.Core;

public sealed record LyricLine(double At, string Text)
{
    public string[] Words { get; } = Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}

public sealed partial class LyricSheet(IReadOnlyList<LyricLine> lines)
{
    const double Pause = 3;
    public IReadOnlyList<LyricLine> Lines { get; } = lines;

    [GeneratedRegex(@"\[(\d+):(\d+(?:[.:]\d+)?)\]")] private static partial Regex Stamp();
    [GeneratedRegex(@"<\d+:\d+(?:[.:]\d+)?>")] private static partial Regex WordStamp();
    [GeneratedRegex(@"\[offset:\s*([+-]?\d+)\]", RegexOptions.IgnoreCase)] private static partial Regex Offset();

    public static LyricSheet? Parse(string? lrc)
    {
        if (string.IsNullOrWhiteSpace(lrc)) return null;
        double shift = Offset().Match(lrc) is { Success: true } o ? int.Parse(o.Groups[1].Value, CultureInfo.InvariantCulture) / 1000.0 : 0;
        var found = new List<LyricLine>();
        foreach (var raw in lrc.Split('\n'))
        {
            var stamps = Stamp().Matches(raw);
            if (stamps.Count == 0) continue;
            var text = string.Join(' ', WordStamp().Replace(Stamp().Replace(raw, ""), "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            foreach (Match s in stamps)
                found.Add(new(Math.Max(0, int.Parse(s.Groups[1].Value) * 60 + double.Parse(s.Groups[2].Value.Replace(':', '.'), CultureInfo.InvariantCulture) - shift), text));
        }
        var sorted = found.OrderBy(l => l.At).ToList();
        var lines = new List<LyricLine>();
        if (sorted.Count > 0 && sorted[0].At > Pause) lines.Add(new(0, ""));
        for (int i = 0; i < sorted.Count; i++)
        {
            bool isGap = sorted[i].Text.Length == 0;
            if (isGap && (lines.LastOrDefault()?.Text.Length == 0 || i + 1 < sorted.Count && sorted[i + 1].At - sorted[i].At < Pause)) continue;
            lines.Add(sorted[i]);
        }
        return lines.Any(l => l.Text.Length > 0) ? new(lines) : null;
    }

    /// <summary>Reads what lrclib.net tells about one song.</summary>
    public static LyricSheet? FromSong(string json) { try { using var all = JsonDocument.Parse(json); return Read(all.RootElement); } catch (JsonException) { return null; } }

    /// <summary>Of the songs lrclib.net found, the one with lyrics whose length is closest. A few seconds off is a different recording.</summary>
    public static LyricSheet? FromSearch(string json, double length)
    {
        try
        {
            using var all = JsonDocument.Parse(json); if (all.RootElement.ValueKind != JsonValueKind.Array) return null;
            return all.RootElement.EnumerateArray().Select(e => (Song: e, Off: e.ValueKind == JsonValueKind.Object && e.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? Math.Abs(d.GetDouble() - length) : double.MaxValue))
                .Where(s => s.Off <= 4).OrderBy(s => s.Off).Select(s => Read(s.Song)).FirstOrDefault(s => s != null);
        }
        catch (JsonException) { return null; }
    }

    static LyricSheet? Read(JsonElement e) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty("syncedLyrics", out var text) && text.ValueKind == JsonValueKind.String ? Parse(text.GetString()) : null;

    public int IndexAt(double seconds)
    {
        int i = Lines.Count - 1;
        while (i > 0 && Lines[i].At > seconds + .25) i--;
        return i;
    }

    /// <summary>How much of a line's time is over, from 0 to 1.</summary>
    public double PartOf(int line, double seconds, double songLength)
    {
        double at = Lines[line].At, next = line + 1 < Lines.Count ? Lines[line + 1].At : songLength; return next <= at ? 1 : Math.Clamp((seconds - at) / (next - at), 0, 1);
    }

    public (double At, double Length)[] Timing(int line, double songLength)
    {
        var words = Lines[line].Words;
        double at = Lines[line].At, next = line + 1 < Lines.Count ? Lines[line + 1].At : songLength > at ? songLength : at + 4;
        double span = Math.Max(.3, Math.Min(next - at - .4, Math.Max(3.9, words.Length * .55))), all = words.Sum(w => w.Length + 2.0);
        var times = new (double, double)[words.Length];
        for (int i = 0; i < words.Length; i++) { double d = span * (words[i].Length + 2) / all; times[i] = (at, d); at += d; }
        return times;
    }
}

public static partial class SongName
{
    [GeneratedRegex(@"\s*[\(\[][^\)\]]*(official|video|audio|lyric|visuali[sz]er|remaster|\bhd\b|\b4k\b|\bmv\b|клип|премьера)[^\)\]]*[\)\]]", RegexOptions.IgnoreCase)] private static partial Regex Noise();
    [GeneratedRegex(@"\s*(- Topic|VEVO)$", RegexOptions.IgnoreCase)] private static partial Regex Channel();

    public static (string Title, string Artist) Clean(string title, string artist)
    {
        title = Noise().Replace(title, "").Trim(); artist = Channel().Replace(artist, "").Trim();
        int dash = title.IndexOf(" - ", StringComparison.Ordinal); if (dash < 0) dash = title.IndexOf(" – ", StringComparison.Ordinal);
        if (dash > 0 && dash + 3 < title.Length) return (title[(dash + 3)..].Trim(), title[..dash].Trim());
        return (title, artist);
    }

    public static bool IsWorthLookingUp(string title, string artist, double length) =>
        title.Length > 0 && artist.Length > 0 && length is > 45 and < 900;
}
