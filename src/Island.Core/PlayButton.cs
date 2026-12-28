namespace Island.Core;

/// <summary>Something on Yandex Music's page: b is a button, t is text, l is a link.</summary>
public readonly record struct Piece(char Kind, string Name);

/// <summary>Finds the button that plays a song by what stands around it, as its name depends on the language.</summary>
public static class PlayButton
{
    public static bool IsPage(string address, Found f)
    {
        if (f == Found.Favorites) return address.Contains("playlistUuid=lk.", StringComparison.Ordinal); if (f == Found.Vibe) return address.Split('?', '#')[0].TrimEnd('/').EndsWith("://desktop", StringComparison.Ordinal);
        var kind = f.IsArtist ? "artist" : "track"; var parts = address.Split('?', '#'); return parts[0].TrimEnd('/').EndsWith($"/{kind}/{f.Id}", StringComparison.Ordinal) || parts.Skip(1).SelectMany(p => p.Split('&')).Contains($"{kind}Id={f.Id}");
    }

    // What the app calls them in each of its languages.
    static readonly string[] Pauses = ["Pause", "Пауза", "Pauza", "Үзіліс"], VibePlays = ["Play My Vibe", "Воспроизведение Моей волны", "Mening toʻlqinimni ijro qilish"], VibePauses = ["Pause My Vibe", "Пауза Моей волны", "Mening toʻlqinimni pauzalash"];
    public static bool IsPause(string name) => Pauses.Contains(name) || VibePauses.Contains(name);

    static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    public static int Find(IReadOnlyList<Piece> all, Found f)
    {
        var seen = all.Select((p, i) => (p.Kind, p.Name, At: i)).Where(p => p.Kind is 'b' or 't' or 'l').ToList(); int head = -1, song = -1;
        if (f == Found.Vibe) return seen.FirstOrDefault(p => p.Kind == 'b' && (VibePlays.Contains(p.Name) || VibePauses.Contains(p.Name)), (Kind: 'b', Name: "", At: -1)).At;
        if (f == Found.Favorites) { int i = Enumerable.Range(0, seen.Count).FirstOrDefault(i => i > 2 && seen[i].Kind == 'b' && seen[i - 1].Kind == 't' && seen[i - 2].Kind == 't', -1); return i < 0 || !seen.Skip(i).Any(p => p.Kind == 'l') ? -1 : seen[i].At; }
        for (int i = 0; i < seen.Count; i++)
        {
            if (seen[i].Kind != 't' || !Same(seen[i].Name, f.Name)) continue;
            int next = seen.FindIndex(i, p => p.Kind == 'b'); if (next < 0) break;
            if (i > 1 && seen[i - 1].Kind == 't' && seen[i - 2].Kind == 'b') song = seen[next].At;
            if (head < 0 && next - i < 12 && (i == 0 || seen[i - 1].Kind != 'l')) head = seen[next].At;
        }
        return f.IsArtist ? head : song;
    }
}
