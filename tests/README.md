# Manual Test Plan

Use this guide to verify Synth manually. Automated test infrastructure is not required for these checks.

## Before testing

- Build the project with `dotnet build src/Synth.csproj`.
- Create one test folder containing:
  - at least 20 supported MP3, WAV, or MP4 files to verify paging
  - at least one unsupported file, such as `.txt`
  - one nested folder containing an MP3 or WAV file
- Keep the test folder on the local machine.
- Confirm Windows Media Player is installed and `WMPlayer.OCX` is registered.

## Run the application

From the repository root:

```powershell
dotnet run --project src/Synth.csproj -- "C:\path\to\test-music"
```

You can also launch the built `Synth.exe` and pass the folder path as a command-line argument.

## Test cases

| ID | Steps | Expected result |
|---|---|---|
| T01 | Run without a folder argument | Usage message appears and the app exits with an error code |
| T02 | Run with a nonexistent folder | A clear folder-not-found error appears |
| T03 | Run with the test folder | The Songs/Playlists main menu opens directly without account selection |
| T04 | Open All Songs | Supported files appear and unsupported files are excluded |
| T05 | Press `W`/`S` and the arrow keys | The highlighted song moves up and down |
| T06 | Press `A`/`D` and Left/Right with 20+ songs | The selection moves back and forward by one page; up to 18 songs appear per page |
| T07 | Press `\`, type part of a title, then Enter | Results filter to matching songs; Enter on a highlighted result starts playback |
| T08 | Press `\`, type a query, then Esc | Search is cancelled and the prior list is restored |
| T09 | Press `I` on a highlighted song | A playlist picker opens; selecting a playlist adds the song |
| T10 | Press Esc from the Songs list | The main menu returns |
| T11 | Open Playlists and press `\` | Playlist names can be searched and filtered |
| T12 | Press `C`, enter a name, and press Enter | A new playlist appears; creating works when the list is initially empty |
| T13 | Open a playlist and navigate with `W`/`S` and arrows | Songs are highlighted; Enter starts playback |
| T14 | Use `I` and `Delete` inside a playlist | A song can be added or removed from the highlighted playlist |
| T15 | On the now-playing screen, press `P`, `R`, `S`, `N`, and `Esc` | Playback pauses, resumes, stops, skips next, and returns to the list |
| T16 | Press `Delete` on a playlist and confirm with `Y` | The highlighted playlist is removed |
| T17 | Press `0` or `Esc` from the main menu | The application exits cleanly |

## Recording results

For each test, record:

- Test ID
- Pass or fail
- Windows and `.NET` versions
- Any error text or unexpected behavior

Test notes can be stored in an additional file under this `tests/` folder.
