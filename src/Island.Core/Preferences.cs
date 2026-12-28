using System.Text.Json;

namespace Island.Core;

public sealed class Preferences
{
    public bool ShowsCalls { get; set; } = true;
    public bool WindsClock { get; set; } = true;
    public bool TakesVolumeKeys { get; set; }
    public bool ShowsKeyboard { get; set; } = true;
    public bool TakesFiles { get; set; } = true;
    public bool CatchesScreenshots { get; set; }
    public bool CatchesDownloads { get; set; }
    public bool PinsLyrics { get; set; }
    public bool ShowsNewYear { get; set; } = true;
    /// <summary>The last year that got its fireworks.</summary>
    public int Celebrated { get; set; }
    public bool ShowsWeather { get; set; }
    public string? City { get; set; }
    public bool SearchesSongs { get; set; }
    /// <summary>0 is as large as on a Mac, 2 is the largest.</summary>
    public int Size { get; set; }
    public string? Player { get; set; }
    /// <summary>A timer or stopwatch that was running.</summary>
    public KeptClock? Clock { get; set; }
    public List<string> KnownPlayers { get; set; } = [];
    public List<string> Shelf { get; set; } = [];

    [System.Text.Json.Serialization.JsonIgnore] public bool IsNew { get; private set; }
    [System.Text.Json.Serialization.JsonIgnore] public double Zoom => Size switch { 2 => 1, 1 => .88, _ => .77 };
    public bool HasShelf => TakesFiles || CatchesScreenshots || CatchesDownloads;

    static readonly JsonSerializerOptions Style = new() { WriteIndented = true };

    public static Preferences Load(string path)
    {
        try { return File.Exists(path) ? (JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path)) ?? new()).Mended() : new() { IsNew = true }; }
        catch (JsonException) { try { File.Copy(path, path + ".broken", true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(); }
    }

    Preferences Mended()
    {
        Size = Math.Clamp(Size, 0, 2); if (string.IsNullOrWhiteSpace(Player)) Player = null; if (string.IsNullOrWhiteSpace(City)) City = null;
        KnownPlayers = [.. (KnownPlayers ?? []).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct()]; Shelf = [.. (Shelf ?? []).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct()]; return this;
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path + ".new", JsonSerializer.Serialize(this, Style));
            File.Move(path + ".new", path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public void Remember(string player)
    {
        if (KnownPlayers.FirstOrDefault() == player) return;
        KnownPlayers.Remove(player); KnownPlayers.Insert(0, player);
        if (KnownPlayers.Count > 6) KnownPlayers.RemoveRange(6, KnownPlayers.Count - 6);
    }
}

public static class CallApps
{
    static readonly (string Key, string Name)[] Known =
    [
        ("ms-teams", "Microsoft Teams"), ("msteams", "Microsoft Teams"), ("teams", "Microsoft Teams"), ("zoom", "Zoom"), ("discord", "Discord"), ("telegram", "Telegram"),
        ("ayugram", "AyuGram"), ("whatsapp", "WhatsApp"), ("skype", "Skype"), ("slack", "Slack"), ("webex", "Webex"), ("viber", "Viber"), ("signal", "Signal"),
        ("facetime", "FaceTime"), ("chrome", "Chrome"), ("msedge", "Edge"), ("firefox", "Firefox"), ("brave", "Brave"), ("opera", "Opera"), ("browser", "Browser"),
    ];

    public static string? NameOf(string id)
    {
        var file = id[(id.LastIndexOfAny(['#', '\\']) + 1)..].ToLowerInvariant();
        return Known.FirstOrDefault(k => file.Contains(k.Key)).Name;
    }
}

public static class CaughtFiles
{
    static readonly string[] Unfinished = [".tmp", ".download", ".!ut"];
    public static bool IsFinished(string name) => !Downloading.Is(name) && !name.StartsWith('.') && !name.StartsWith("~$") && !name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)
        && !Unfinished.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase));

    public static string Size(long bytes) => bytes < 1000 ? $"{bytes} bytes" : bytes < 1_000_000 ? $"{bytes / 1000.0:0} KB" : bytes < 1_000_000_000 ? FormattableString.Invariant($"{bytes / 1e6:0.0} MB") : FormattableString.Invariant($"{bytes / 1e9:0.0} GB");
}
