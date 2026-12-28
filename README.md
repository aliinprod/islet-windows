# Islet for Windows

An island at the top of the screen. It shows what's playing, timers, calls and files, and stays out of the way the rest of the time. C#, .NET 10, WPF, no packages from outside.

## What it does

- **Music**: cover, player buttons, sound output, lyrics in time with the song. Works with any player Windows knows about.
- **Yandex Music**: search from the island, My Favorites, My Vibe, and a heart for the song that's on. The app itself stays where it is.
- **Timer and stopwatch**: pull the island down, further for more minutes. They go on after a restart.
- **Calls**: how long you've been talking, and a microphone button.
- **Shelf**: drop files on the island, take them out anywhere. Can catch screenshots and downloads.
- **Volume, keyboard language, Caps Lock, charging, headphones**, and a note when Claude Code is done.
- **Weather**, and lights, snow and fireworks around New Year.

Weather, song search, the volume keys and catching files are off until you switch them on.

## What leaves the PC

| To | What | When |
| --- | --- | --- |
| lrclib.net | title, artist, album and length of the song | a song with a known length plays |
| api.music.yandex.net | the words you search for | song search is on |
| open-meteo.com | the city, then its rough coordinates | weather is on |

No account, no tracking.

## Build and install

Needs Windows 10 2004 or later and the .NET 10 SDK.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

`build.ps1` runs the tests, builds into `app` and checks the result. `install.ps1` asks a running Islet to quit, copies `app` to `%LOCALAPPDATA%\Programs\Islet` and starts it. `uninstall.ps1` in that folder takes it off again. Settings stay in `%APPDATA%\Islet`.

## Where things are

| Folder | What |
| --- | --- |
| `src/Island.Core` | states, sizes, springs, lyrics, timers, settings. No windows, all of it testable |
| `src/Island.App/Services` | what Windows and the players say: media, sound, calls, files, the glass |
| `src/Island.App/Ui` | the island, its pages, the settings window |
| `tests/Island.Tests` | tests of the core, a plain program without a framework |

A build with `-p:Probe=true` takes commands from the standard input, such as `music`, `open Music` or `shot file.png`, together with `--alone`. It keeps its own settings and never goes into `app`.

## Not checked yet

150% scale, a second monitor, real headphones' battery, a real call.
