# Synth

A simple CLI-based music player built in C# using the Windows Media Player COM component through late binding. No generated `Interop.WMPLib.dll` is required.

## Loading a music folder

Pass a folder path when launching Synth, or drag the folder onto `Synth.exe`:

```powershell
dotnet run --project src/Synth.csproj -- "C:\Music"
```

Synth scans the folder recursively. MP3, WAV, and MP4 files appear in Songs;
each subfolder becomes a playlist named by its path relative to the selected
folder and contains the supported files beneath it.

## Keyboard controls

The main menu opens **All songs**, **Playlists** or (while a song is loaded)
**Now playing**; use the arrows + `Enter` or the number keys, and `0` or `Esc`
to exit. In any list, `W`/`Up` and `S`/`Down` move the highlighted selection,
`A`/`Left` and `D`/`Right` move by one page, `Home`/`End` jump to the first/last
item, `Enter` selects, and `Esc` goes back. Press `\` (or `/`) to search: the
list filters live while you type, `Enter` keeps the filter, `Esc` cancels it.
While a filter is active, the first `Esc` clears it. `Tab` jumps to the
now-playing screen from any list.

In All Songs, press `I` on a highlighted song to add it to a playlist. In the
Playlists list, press `C` to create a playlist and `Delete` to remove the
highlighted playlist. In a playlist, `Enter` plays a song, `I` adds a song, and
`Delete` removes the highlighted song. The now-playing screen uses `Space` to
play/pause, `P` to pause, `R` to resume, `S` to stop, `N` for next, `V` to
switch the visualizer (smooth / blocks / off), and `Esc` to return.

`N` plays the next song of the list the current song was started from: in a
playlist it continues in that playlist, from All songs it continues there. The
now-playing screen shows which song is **up next** and the position in the
list (e.g. `Road trip · 3/12`). Times longer than an hour are shown with hours
(`1:15:30`).

## Visual effects

On Windows 10/11 (cmd or Windows Terminal) Synth turns on ANSI escape-code
support and draws coloured, flicker-free screens: gradient headers, a
highlighted selection bar, live search highlighting, pop-up dialogs, a mini
player at the bottom of every menu, and an animated spectrum visualizer that
follows the loudness of the default audio device. The menus resize with the
window.

If escape codes can't be enabled (older Windows, output redirected to a file)
Synth automatically falls back to plain text menus. Set the environment
variable `SYNTH_NO_FX=1` to force the plain mode. If the smooth spectrum bars
show up as boxes in your console font, press `V` for the `blocks` style.

---

# Windows Media Player COM

The player activates the registered `WMPlayer.OCX` COM component with
`Type.GetTypeFromProgID` and `Activator.CreateInstance`. Calls such as `URL`,
`controls.play()`, `controls.pause()`, `controls.stop()`, and
`newMedia(path).duration` are late-bound, so the project does not need a
`COMReference` or a generated `Interop.WMPLib.dll`.

Windows Media Player must be installed and registered on the machine. This
project targets Windows because the COM component is Windows-only.

---

# ▶Basic Example

```csharp
Type playerType = Type.GetTypeFromProgID("WMPlayer.OCX")
    ?? throw new InvalidOperationException("Windows Media Player is not registered.");
dynamic player = Activator.CreateInstance(playerType)
    ?? throw new InvalidOperationException("Windows Media Player could not be activated.");

player.URL = @"C:\Music\song.mp3";
player.controls.play();
```

---

# Getting Song Duration

```csharp
dynamic media = player.newMedia(@"C:\Music\song.mp3");
double duration = media.duration; // in seconds
```

Convert to readable format:

```csharp
TimeSpan time = TimeSpan.FromSeconds(duration);
Console.WriteLine(time.ToString(@"mm\:ss"));
```

---

# Important Notes

* Windows Media Player COM is Windows-only
* Media loading is asynchronous
* Duration might return `0` if accessed too early
* Works best with local files (not streaming)

---

