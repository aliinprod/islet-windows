using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Island.Core;

/// <summary>What Claude Code hands to its hooks, if it is worth disturbing anyone for.</summary>
public sealed record ClaudeNote(bool NeedsYou, string? Project, string Session)
{
    public static readonly string[] Questions = ["permission_prompt", "elicitation_dialog", "elicitation_url_dialog", "agent_needs_input"];

    public static ClaudeNote? Read(string text)
    {
        try
        {
            if (JsonNode.Parse(text) is not JsonObject said || said["agent_id"] != null) return null;
            bool needs = false;
            switch (Word(said, "hook_event_name"))
            {
                case "Stop": if (said["background_tasks"] is JsonArray { Count: > 0 }) return null; break;
                case "Notification": if (!Questions.Contains(Word(said, "notification_type"))) return null; needs = true; break;
                default: return null;
            }
            var folder = (Word(said, "cwd") ?? "").TrimEnd('\\', '/'); var name = folder[(folder.LastIndexOfAny(['\\', '/']) + 1)..];
            return new(needs, name.Length == 0 || name.EndsWith(':') ? null : name, Word(said, "session_id") ?? "");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return null; }
    }

    static string? Word(JsonObject from, string name) => from[name] is JsonValue v && v.TryGetValue(out string? s) ? s : null;
}

/// <summary>Adds Islet's hooks to Claude Code's settings and takes them out again. The rest keeps its content and order.</summary>
public static class ClaudeHooks
{
    static readonly string[] Events = ["Stop", "Notification"];
    const string Mark = "--claude";
    static readonly JsonSerializerOptions Style = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    static bool IsOurs(JsonNode? hook) => hook is JsonObject h && h["command"] is JsonValue c && c.TryGetValue(out string? s) && s.EndsWith("Islet.exe", StringComparison.OrdinalIgnoreCase)
        && h["args"] is JsonArray a && a.Any(x => x is JsonValue v && v.TryGetValue(out string? t) && t == Mark);

    static JsonObject? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        try { return JsonNode.Parse(text, documentOptions: new() { AllowDuplicateProperties = false }) as JsonObject; }
        catch (Exception e) when (e is JsonException or ArgumentException) { return null; }
    }

    public static bool AreIn(string? text, string program) => Parse(text)?["hooks"] is JsonObject hooks && Events.All(e => hooks[e] is JsonArray groups
        && groups.Any(g => g is JsonObject o && o["hooks"] is JsonArray all && all.Any(h => IsOurs(h) && string.Equals((string?)h!["command"], program, StringComparison.OrdinalIgnoreCase))));

    /// <returns>The new text, or null if the settings can't be understood and have to stay as they are.</returns>
    public static string? Change(string? text, string program, bool adds)
    {
        if (Parse(text) is not { } settings) return null;
        if (settings["hooks"] is { } found && found is not JsonObject || settings.ContainsKey("hooks") && settings["hooks"] == null) return null;
        var hooks = settings["hooks"] as JsonObject ?? [];
        foreach (var name in Events)
        {
            if (!hooks.ContainsKey(name)) continue; if (hooks[name] is not JsonArray groups) return null;
            foreach (var group in groups.ToList())
            {
                if (group is not JsonObject g || g["hooks"] is not JsonArray all || !all.Any(IsOurs)) continue;
                foreach (var h in all.Where(IsOurs).ToList()) all.Remove(h); if (all.Count == 0) groups.Remove(group);
            }
            if (groups.Count == 0) hooks.Remove(name);
        }
        if (adds)
            foreach (var name in Events)
            {
                if (hooks[name] is not JsonArray groups) hooks[name] = groups = [];
                var group = new JsonObject(); if (name == "Notification") group["matcher"] = string.Join('|', ClaudeNote.Questions);
                group["hooks"] = new JsonArray(new JsonObject { ["type"] = "command", ["command"] = program, ["args"] = new JsonArray(Mark), ["async"] = true, ["timeout"] = 10 }); groups.Add((JsonNode)group);
            }
        if (hooks.Count == 0) { if (!adds) settings.Remove("hooks"); } else if (settings["hooks"] == null) settings["hooks"] = hooks;
        var result = settings.ToJsonString(Style) + (text?.EndsWith('\n') == true ? "\n" : ""); return text?.Contains("\r\n") == false ? result.Replace("\r\n", "\n") : result;
    }
}
