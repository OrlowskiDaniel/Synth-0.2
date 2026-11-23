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

The main menu opens **All songs** or **Playlists**; press `0` or `Esc` to exit.
In either list, `W`/`Up` and `S`/`Down` move the highlighted selection, `A`/`Left`
and `D`/`Right` move by one page, `Enter` selects, and `Esc` goes back. Each
page shows up to 18 items. Press `\` to enter a search; type a title or artist
(or playlist name), press `Enter` to apply, or `Esc` to cancel the search.

In All Songs, press `I` on a highlighted song to add it to a playlist. In the
Playlists list, press `C` to create a playlist and `Delete` to remove the
highlighted playlist. In a playlist, `Enter` plays a song, `I` adds a song, and
`Delete` removes the highlighted song. The now-playing screen uses `P` to
pause, `R` to resume, `S` to stop, `N` for next, and `Esc` to return.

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

