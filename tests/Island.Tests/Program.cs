using Island.Core;

int failed = 0, passed = 0;
void Is<T>(string what, T got, T want) { if (EqualityComparer<T>.Default.Equals(got, want)) passed++; else { failed++; Console.WriteLine($"FAILED {what}: got {got}, wanted {want}"); } }
void Near(string what, double got, double want, double by = .01) { if (Math.Abs(got - want) <= by) passed++; else { failed++; Console.WriteLine($"FAILED {what}: got {got}, wanted {want}"); } }

var spring = new Spring(36); spring.Aim(306, Move.Open);
double top = 0, time = 0; while (spring.Step(1 / 234.0) && time < 3) { top = Math.Max(top, spring.X); time += 1 / 234.0; }
Is("spring settles", spring.X, 306.0); Is("spring overshoots a little", top is > 306.5 and < 312, true); Is("spring is quick", time < 1, true);
var turned = new Spring(36); turned.Aim(306, Move.Open); for (int i = 0; i < 25; i++) turned.Step(.0043);
double speed = turned.V; turned.Aim(36, Move.Close); Is("turning back keeps the speed", turned.V, speed);
var slow = new Spring(0); slow.Aim(100, Move.Close); var fast = new Spring(0); fast.Aim(100, Move.Close);
for (int i = 0; i < 6; i++) slow.Step(1 / 30.0); for (int i = 0; i < 48; i++) fast.Step(1 / 240.0); Near("same at any frame rate", slow.X, fast.X, 1.5);

var s = new IslandState(); Is("nothing", s.Mode, Mode.Thin); s.IsPeeking = true; Is("nothing, pointed at", s.Mode, Mode.Resting); s.IsPeeking = false;
s.HasTrack = s.IsPlaying = true; Is("music", s.Mode, Mode.Compact); s.PinsLyrics = true; Is("no lyrics to pin", s.Mode, Mode.Compact); s.HasLyrics = true; Is("lyrics", s.Mode, Mode.Lyric);
s.Call = new("Zoom", null); Is("call hides lyrics", s.Mode, Mode.Compact); Is("opens on the call", s.FirstPage(false), Page.Call); s.Call = null;
s.Clock = Countdown.Minutes(5); Is("opens on music from the left", s.FirstPage(false), Page.Music); Is("opens on the timer from the right", s.FirstPage(true), Page.Timer);
s.Flash = Flash.Level; Is("flash", s.Mode, Mode.Flash); s.Open = Page.Music; Is("open wins over flash", s.Mode, Mode.Open); s.Pull = new(36); Is("winding wins over open", s.Mode, Mode.Winding); s.Drop = Zone.None; Is("drop wins", s.Mode, Mode.Drop);
s = new() { ShelfCount = 2 }; Is("opens on the shelf", s.FirstPage(false), Page.Shelf); s.HasShelf = false; Is("without a shelf", s.FirstPage(false), Page.Music);

s = new() { HasTrack = true, IsPlaying = true }; var l = new IslandLayout(s, 100); Is("compact size", (l.W, l.H), (150.0, 36.0)); Is("cover and bars", (l.Shows(Part.Art), l.Shows(Part.Bars), l.Shows(Part.Digits)), (true, true, false));
s.Clock = Countdown.Minutes(5); l = new(s, 100); Is("digits instead of bars", (l.Shows(Part.Bars), l.Shows(Part.Digits)), (false, true)); Is("digits fit", l[Part.Digits].X + 100 * 14.5 / 43 < l.W / 2, true);
s.Open = Page.Music; l = new(s, 100); Is("without lyrics it's lower", l.H, 188.0); s.HasLyrics = true; Is("with lyrics", new IslandLayout(s, 100).H, 306.0);
s.Open = null; s.Pull = new(36) { By = 400 }; l = new(s, 100); Is("pulling never runs away", l.H < 194 + 67, true); Is("pulling moves it", l.H > 194 + 40, true);

Is("first stop", TimerStops.Minutes[0], 1); Is("last stop", TimerStops.Minutes[^1], 180); Is("stops", TimerStops.Last, 32); Is("20 after 15", TimerStops.Minutes[15], 20); Is("75 after 60", TimerStops.Minutes[24], 75);
Is("barely pulled", TimerStops.At(10, null), (int?)null); Is("stopwatch first", TimerStops.At(40, null), (int?)0); Is("one minute", TimerStops.At(60, 0), (int?)1); Is("doesn't flicker at an edge", TimerStops.At(62.5, 1), (int?)1);
Is("label", TimerStops.Label(26), "1 h 30 min"); Near("position of 17.5 min", TimerStops.Position(17.5), 15.5);
var c = Countdown.Minutes(1); Is("runs", c.Advance(30), false); Near("half left", c.Left, .5); c.AddMinute(); Near("one more", c.Seconds, 90); Is("rings", c.Advance(91), true);
var up = Countdown.Stopwatch(); up.Advance(61.25); Is("stopwatch text", TimeText.Of(up.Seconds, true), "1:01.2"); Is("hours", TimeText.Of(3723), "1:02:03"); up.IsPaused = true; up.Advance(5); Near("paused", up.Seconds, 61.25);

var sheet = LyricSheet.Parse("[ar:Someone]\n[00:12.50]Hello there my friend\n[00:16.00]\n[00:17.00]Second <00:17.50>line\n[00:20.00]\n[00:30.00][01:00.00]Chorus\r\n")!;
Is("lines", string.Join("|", sheet.Lines.Select(x => $"{x.At:0.0}{x.Text}")), "0.0|12.5Hello there my friend|17.0Second line|20.0|30.0Chorus|60.0Chorus");
Is("line at", sheet.IndexAt(13), 1); Is("line a moment early", sheet.IndexAt(16.8), 2); Is("before all", sheet.IndexAt(0), 0);
var words = sheet.Timing(1, 100); Is("a time for every word", words.Length, 4); Is("words in order", words.Zip(words.Skip(1)).All(p => p.Second.At > p.First.At), true); Is("sung before the next line", words[^1].At + words[^1].Length < 17, true);
Is("no lyrics", LyricSheet.Parse("just text"), null); Near("offset", LyricSheet.Parse("[offset:+500]\n[00:10.00]Hi")!.Lines[1].At, 9.5);
Is("video title", SongName.Clean("Lola Marsden - Night Bus (Official Video)", "LolaVEVO"), ("Night Bus", "Lola Marsden")); Is("plain title", SongName.Clean("Night Bus", "Lola Marsden - Topic"), ("Night Bus", "Lola Marsden"));
Is("a film isn't looked up", SongName.IsWorthLookingUp("Film", "Channel", 5400), false);

Rgb[] Fill(params Rgb[] px) => [.. Enumerable.Range(0, 65).Select(i => px[i % px.Length])];
foreach (var (name, px) in new[] { ("white", Fill(new Rgb(250, 249, 246))), ("sky", Fill(new(110, 175, 235), new(245, 250, 255))), ("red", Fill(new(230, 60, 40), new(150, 20, 60))), ("night", Fill(new(16, 22, 60), new(60, 50, 90))), ("black", Fill(new Rgb(0, 0, 0))) })
{
    var t = Tint.ForIsland(px, false); var mean = new Rgb(px.Average(p => p.R), px.Average(p => p.G), px.Average(p => p.B));
    Is($"{name}: readable", px.All(p => Rgb.Contrast(t.IsLight ? Rgb.Ink : Rgb.White, p.Mix(mean, .38).Mix(t.Color, t.Alpha)) >= 4.45), true);
    Is($"{name}: still see-through", t.Alpha < .6, true); Is($"{name}: never black", t.Color.Light > .03, true);
    var w = Tint.ForWindow(px, null); Is($"{name}: window tone", w.IsLight, name is "white" or "sky" or "red" && mean.Light > .13 || name is "white" or "sky");
}
Is("tone doesn't flip back and forth", Tint.ForIsland(Fill(new Rgb(150, 150, 150)), true).IsLight, true); Is("tone from the other side", Tint.ForIsland(Fill(new Rgb(150, 150, 150)), false).IsLight, false);

var noon = new DateTime(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc); var tea = Countdown.Minutes(5); tea.Advance(60); var note = tea.Keep(noon);
Near("a timer goes on after a restart", Countdown.Resume(note, noon.AddSeconds(100))!.Seconds, 140); Near("its ring as well", Countdown.Resume(note, noon.AddSeconds(90))!.Left, .5); Is("it rings if it just ran out", Countdown.Resume(note, noon.AddMinutes(9))!.Advance(.1), true); Is("not hours later", Countdown.Resume(note, noon.AddHours(3)), null);
tea.IsPaused = true; Near("a paused one waits", Countdown.Resume(tea.Keep(noon), noon.AddDays(3))!.Seconds, 240); up.IsPaused = false; Near("so does the stopwatch go on", Countdown.Resume(up.Keep(noon), noon.AddSeconds(10))!.Seconds, 71.25); Is("nothing kept", Countdown.Resume(null, noon), null);
Is("written down only when it changes", (note.IsAsGoodAs(tea.Keep(noon), noon), (tea.Keep(noon) with { IsPaused = false, Seconds = 200 }).IsAsGoodAs(note, noon.AddSeconds(0)), (note with { At = noon.AddSeconds(30), Seconds = 210 }).IsAsGoodAs(note, noon.AddSeconds(30))), (false, false, true));
string Lrc(string words, string length) => $$"""{"duration":{{length}},"syncedLyrics":{{(words == "" ? "null" : $"\"[00:01.00]{words}\"")}}}""";
Is("lyrics of one song", LyricSheet.FromSong(Lrc("hello there", "200"))!.Lines[0].Text, "hello there"); Is("a song without lyrics", LyricSheet.FromSong(Lrc("", "200")), null); Is("no answer at all", (LyricSheet.FromSong("<html>"), LyricSheet.FromSearch("<html>", 200), LyricSheet.FromSearch("{}", 200)), (null, null, null));
Is("the closest length wins", LyricSheet.FromSearch($"[{Lrc("far", "203")},{Lrc("", "200")},{Lrc("near", "201.5")},{Lrc("other", "260")}]", 200)!.Lines[0].Text, "near"); Is("another recording isn't taken", LyricSheet.FromSearch($"[{Lrc("live", "206")},5,null]", 200), null);
Is("version", About.Version, "0.1");
Is("call app", CallApps.NameOf(@"C:#Users#me#AppData#Local#Discord#app-1.0#Discord.exe"), "Discord"); Is("not a call", CallApps.NameOf(@"C:#Tools#recorder.exe"), null); Is("store app", CallApps.NameOf("MSTeams_8wekyb3d8bbwe"), "Microsoft Teams");
Is("unfinished download", CaughtFiles.IsFinished("film.mkv.crdownload"), false); Is("finished", CaughtFiles.IsFinished("film.mkv"), true); Is("size", CaughtFiles.Size(2_400_000), "2.4 MB");
var file = Path.Combine(Path.GetTempPath(), $"islet-{Guid.NewGuid():N}.json"); var pr = new Preferences { PinsLyrics = true, Player = "x" }; pr.Remember("a"); pr.Remember("b"); pr.Remember("a"); pr.Save(file);
var back = Preferences.Load(file); Is("settings come back", (back.PinsLyrics, back.Player, string.Join("", back.KnownPlayers), back.TakesVolumeKeys), (true, "x", "ab", false)); File.WriteAllText(file, "{oops"); Is("broken settings", Preferences.Load(file).ShowsCalls, true); Is("broken settings are kept aside", File.ReadAllText(file + ".broken"), "{oops"); File.Delete(file + ".broken");
File.WriteAllText(file, """{"KnownPlayers":null,"Shelf":["C:/a.png",null,"C:/a.png",""],"Size":9,"City":" ","Unknown":1}"""); var odd = Preferences.Load(file); Is("odd settings are mended", (odd.KnownPlayers.Count, string.Join("|", odd.Shelf), odd.Size, odd.City), (0, "C:/a.png", 2, null)); File.Delete(file);

Is("no New Year in summer", NewYear.At(new(2026, 7, 1)), null); Is("not yet on 14 December", NewYear.At(new(2026, 12, 14, 23, 59, 59)), null); Is("begins on 15 December", NewYear.At(new(2026, 12, 15))!.Words, "2027 in 17 days");
Is("days", NewYear.At(new(2026, 12, 28, 2, 0, 0))!.Words, "2027 in 3 days"); Is("one day", NewYear.At(new(2026, 12, 30, 12, 0, 0))!.Words, "2027 in 1 day"); Is("hours", NewYear.At(new(2026, 12, 31, 18, 30, 0))!.Words, "2027 in 5 hours");
var eve = NewYear.At(new(2026, 12, 31, 23, 10, 0))!; Is("last hour", (eve.IsLastHour, eve.HasBegun, eve.Words), (true, false, "2027 is close")); var first = NewYear.At(new(2027, 1, 1))!; Is("begun", (first.HasBegun, first.IsLastHour, first.Words, first.Year), (true, false, "Happy 2027", 2027));
Is("fireworks once", (first.IsWorthCelebrating(0), first.IsWorthCelebrating(2027)), (true, false)); Is("not two days late", (NewYear.At(new(2027, 1, 2, 11, 0, 0))!.IsWorthCelebrating(2026), NewYear.At(new(2027, 1, 2, 13, 0, 0))!.IsWorthCelebrating(2026)), (true, false)); Is("not before", eve.IsWorthCelebrating(0), false); Is("over on 8 January", (NewYear.At(new(2027, 1, 7, 23, 0, 0)) != null, NewYear.At(new(2027, 1, 8))), (true, null));

string Said(string more, string at = @"C:\\work\\shop") => $"{{\"session_id\":\"s1\",\"cwd\":\"{at}\",{more}}}";
Is("Claude is done", ClaudeNote.Read(Said("\"hook_event_name\":\"Stop\",\"background_tasks\":[]")), new ClaudeNote(false, "shop", "s1")); Is("Claude only waits", ClaudeNote.Read(Said("\"hook_event_name\":\"Stop\",\"background_tasks\":[{\"id\":\"1\"}]")), null); Is("a helper", ClaudeNote.Read(Said("\"hook_event_name\":\"Stop\",\"agent_id\":\"a\"")), null);
Is("Claude asks", ClaudeNote.Read(Said("\"hook_event_name\":\"Notification\",\"notification_type\":\"permission_prompt\"", "/home/me/api/")), new ClaudeNote(true, "api", "s1")); Is("idle isn't news", ClaudeNote.Read(Said("\"hook_event_name\":\"Notification\",\"notification_type\":\"idle_prompt\"")), null); Is("no folder name", ClaudeNote.Read(Said("\"hook_event_name\":\"Stop\"", @"C:\\"))!.Project, null); Is("not a note", (ClaudeNote.Read("hello"), ClaudeNote.Read("[1]")), (null, null));

const string app = @"C:\Users\me\AppData\Local\Programs\Islet\Islet.exe"; var theirs = "{\n  \"theme\": \"dark\",\n  \"hooks\": {\n    \"Stop\": [\n      {\n        \"hooks\": [\n          {\n            \"type\": \"command\",\n            \"command\": \"say 'готово' && echo <ok>\"\n          }\n        ]\n      }\n    ],\n    \"PreToolUse\": []\n  },\n  \"model\": \"opus\"\n}";
var with = ClaudeHooks.Change(theirs, app, true)!; Is("hooks are in", (ClaudeHooks.AreIn(with, app), ClaudeHooks.AreIn(theirs, app), ClaudeHooks.AreIn(with, @"D:\Islet.exe")), (true, false, false)); Is("nothing of theirs changed", ClaudeHooks.Change(with, app, false), theirs); Is("adding twice is the same", ClaudeHooks.Change(with, app, true), with); Is("the last line end stays", ClaudeHooks.Change(ClaudeHooks.Change(theirs + "\n", app, true), app, false), theirs + "\n");
Is("order stays", with.IndexOf("theme") < with.IndexOf("\"hooks\"") && with.IndexOf("PreToolUse") < with.IndexOf("Notification") && with.IndexOf("Notification") < with.IndexOf("model"), true); Is("their words stay", with.Contains("say 'готово' && echo <ok>"), true); var alone = ClaudeHooks.Change(null, app, true)!; Is("no settings yet", ClaudeHooks.AreIn(alone, app), true); Is("and out again", ClaudeHooks.Change(alone, app, false), "{}");
Is("unreadable stays", new[] { "{ broken", "[]", "{\"hooks\": 5}", "{\"hooks\": {\"Stop\": {}}}", "{\"hooks\": null}", "{\"a\":1,\"a\":2}", "// note\n{}" }.All(t => ClaudeHooks.Change(t, app, true) == null), true);

Is("sky", (Weather.SkyOf(0), Weather.SkyOf(2), Weather.SkyOf(3), Weather.SkyOf(45), Weather.SkyOf(61), Weather.SkyOf(75), Weather.SkyOf(86), Weather.SkyOf(95)), (Sky.Clear, Sky.Partly, Sky.Cloudy, Sky.Fog, Sky.Rain, Sky.Snow, Sky.Snow, Sky.Storm)); Is("weather", Weather.Read("{\"current\":{\"temperature_2m\":-4.5,\"weather_code\":71,\"is_day\":0}}"), new Weather(-4.5, Sky.Snow, false)); Is("no weather", Weather.Read("{}"), null);
Is("degrees", (new Weather(-4.5, Sky.Snow, true).Text(false), new Weather(-.3, Sky.Snow, true).Text(false), new Weather(20, Sky.Clear, true).Text(true)), ("−5°", "0°", "68°")); Is("city of a time zone", (Place.CityOf("Asia/Tashkent"), Place.CityOf("America/Argentina/Buenos_Aires"), Place.CityOf("Etc/UTC"), Place.CityOf("UTC")), ("Tashkent", "Buenos Aires", null, null)); Is("no such city", Place.Read("{\"generationtime_ms\":0.5}"), null);
var hits = Found.Read("{\"result\":{\"results\":[{\"type\":\"artist\",\"artist\":{\"id\":\"79215\",\"name\":\"Queen\",\"cover\":{\"uri\":\"a.b/%%\"}}},{\"type\":\"track\",\"track\":{\"id\":\"12\",\"title\":\"One\",\"version\":\"Live\",\"artists\":[{\"name\":\"A\"},{\"name\":\"B\"}],\"albums\":[{\"id\":7}]}},{\"type\":\"track\",\"track\":{\"id\":\"13\",\"title\":\"Gone\",\"available\":false}},{\"type\":\"track\",\"track\":{\"id\":\"x&y\",\"title\":\"Odd\"}}]}}")!;
Is("search", string.Join("|", hits.Select(f => $"{f.Title},{f.Detail},{f.Link},{f.Cover}")), "Queen,Artist,yandexmusic://artist/79215,https://a.b/100x100|One (Live),A, B,yandexmusic://album/7/track/12,"); Is("not an answer", Found.Read("<html>"), null);
Piece[] page = [new('b', "Cover"), new('t', "Single"), new('t', "One"), new('b', "1 more artist"), new('b', "Play"), new('l', "Track One"), new('t', "One"), new('.', "x"), new('b', "Close"), new('t', "Track"), new('t', "One"), new('l', "Artist A"), new('t', "A"), new('b', "Play"), new('b', "Like")];
Is("song's button", PlayButton.Find(page, hits[1]), 13); Is("not there yet", PlayButton.Find([.. page[3..8]], hits[1]), -1); Is("artist's button", PlayButton.Find([new('b', "Back"), new('b', "Photos"), new('t', "Artist"), new('.', ""), new('t', "Куин"), new('t', "9 listeners"), new('b', "Play"), new('l', "New album"), new('b', "Like"), new('l', "Queen")], hits[0]), 6);
Is("favorites", (Found.Favorites.Link, PlayButton.IsPage("music-application://desktop/playlists?playlistUuid=lk.9d", Found.Favorites), PlayButton.Find([new('b', "Back"), new('b', "Cover"), new('t', "Playlist"), new('t', "Любое"), new('b', "Play"), new('b', "Pin"), new('l', "Song")], Found.Favorites)), ("yandexmusic://mymusic/favorite_tracks", true, 4));
Is("my vibe", (Found.Vibe.Link, PlayButton.IsPage("music-application://desktop/", Found.Vibe), PlayButton.IsPage("music-application://desktop/chart", Found.Vibe), PlayButton.Find([new('b', "Hide"), new('b', "Воспроизведение Моей волны")], Found.Vibe), PlayButton.Find([new('b', "Playback")], Found.Vibe)), ("yandexmusic:///", true, false, 1, -1));
Is("like button", (PlayButton.Heart([new('b', "Like"), new('b', "Fullscreen player"), new('b', "Like"), new('b', "Shuffle"), new('b', "Previous song"), new('b', "Like")]), PlayButton.Heart([new('b', "Нравится"), new('b', "Предыдущая песня")]), PlayButton.Heart([new('b', "Like"), new('b', "Next song")]), PlayButton.Heart([new('t', "Like"), new('b', "Previous song")])), (2, 0, -1, -1));
Is("song's page", PlayButton.IsPage("app://desktop/album/7/track/12?x=1", hits[1]), true); Is("song's page in the app", PlayButton.IsPage("music-application://desktop/album/track?albumId=7&trackId=12", hits[1]), true); Is("another page", PlayButton.IsPage("app://desktop/album/7/track/112", hits[1]), false);
Is("downloads", (Downloading.Is("a.mkv.crdownload"), Downloading.Is("a.mkv"), Downloading.NameOf("a.mkv.crdownload"), Downloading.NameOf("Unconfirmed 123.crdownload"), Downloading.NameOf("x8Kq.part"), Downloading.NameOf("b.zip.part")), (true, false, "a.mkv", null, null, "b.zip"));

s = new() { IsLoading = true }; Is("a download shows itself", (s.Mode, new IslandLayout(s, 100).Shows(Part.Load), new IslandLayout(s, 100).Shows(Part.Bars)), (Mode.Compact, true, false)); s.HasTrack = s.IsPlaying = true; Is("music comes first", (new IslandLayout(s, 100).Shows(Part.Load), new IslandLayout(s, 100).Shows(Part.Bars)), (false, true));
s = new() { CountsYear = true }; l = new(s, 100); Is("the last hour", (s.Mode, l.Shows(Part.Tree), l.Shows(Part.Digits), l.Shows(Part.Ring)), (Mode.Compact, true, true, false)); s.Clock = Countdown.Minutes(5); l = new(s, 100); Is("a timer comes before it", (l.Shows(Part.Tree), l.Shows(Part.Ring)), (false, true)); s.Open = Page.Search; s.FoundRows = 4; Is("room for what was found", new IslandLayout(s, 100).H, 280.0);
Near("half of a pause", LyricSheet.Parse("[00:10.00]Hi\n[00:20.00]\n[00:30.00]Again")!.PartOf(2, 25, 60), .5);

Console.WriteLine($"{passed} passed, {failed} failed"); return failed == 0 ? 0 : 1;
