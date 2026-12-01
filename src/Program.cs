using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Synth;

internal class Program
{
    // one Client for the whole app
    static Client client = null!;

    private static void Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: Synth <folder-path>");
            Environment.ExitCode = 1;
            return;
        }

        (List<User> users, List<Album> albums, List<Song> songs) library;
        try
        {
            library = DataLoader.Load(args[0]);
            client = new Client(library.users, library.albums, library.songs);
        }
        catch (Exception exception) when (
            exception is ArgumentException ||
            exception is IOException ||
            exception is UnauthorizedAccessException ||
            exception is COMException ||
            exception is InvalidOperationException)
        {
            Console.Error.WriteLine($"Could not load music folder: {exception.Message}");
            Environment.ExitCode = 1;
            return;
        }

        Ui.Player = client;
        Ui.BeginApp();
        try
        {
            RunMainMenu();
        }
        finally
        {
            Ui.EndApp();
        }
        Console.WriteLine("\nGoodbye!");
    }

    // --------------
    // MAIN MENU
    // --------------

    // Key = shortcut key, Run = null means "exit"
    private sealed record MenuEntry(char Key, string Label, string Detail, Action? Run);

    private static List<MenuEntry> BuildMainMenu()
    {
        var entries = new List<MenuEntry>
        {
            new('1', "All songs", $"{client.Songs.Count} tracks", HandleSongsMenu),
            new('2', "Playlists", $"{client.Playlists.Count} playlists", HandlePlaylistMenu),
        };

        Song? current = client.GetCurrentSong();
        if (current != null)
            entries.Add(new('3', "Now playing", current.Title, () => NowPlayingScreen.Show(client)));

        entries.Add(new('0', "Exit", "", null));
        return entries;
    }

    private static void RunMainMenu()
    {
        int selected = 0;
        while (true)
        {
            List<MenuEntry> entries = BuildMainMenu();
            selected = Math.Clamp(selected, 0, entries.Count - 1);

            if (Ui.Fancy) DrawMainMenuFancy(entries, selected);
            else DrawMainMenuPlain(entries);

            ConsoleKeyInfo? maybeKey = Ui.ReadKey(Ui.RefreshMs);
            if (maybeKey == null) continue;
            ConsoleKeyInfo key = maybeKey.Value;

            MenuEntry? chosen = null;
            char c = char.ToLowerInvariant(key.KeyChar);

            if (key.Key == ConsoleKey.Escape)
                return;
            if (key.Key == ConsoleKey.UpArrow || c == 'w')
                selected = (selected - 1 + entries.Count) % entries.Count;
            else if (key.Key == ConsoleKey.DownArrow || c == 's')
                selected = (selected + 1) % entries.Count;
            else if (key.Key == ConsoleKey.Enter)
                chosen = entries[selected];
            else if (key.Key == ConsoleKey.Tab && client.GetCurrentSong() != null)
                NowPlayingScreen.Show(client);
            else
                chosen = entries.FirstOrDefault(e => e.Key == key.KeyChar);

            if (chosen == null) continue;
            if (chosen.Run == null) return; // exit
            selected = entries.IndexOf(chosen);
            chosen.Run();
        }
    }

    private static readonly string[] Logo =
    {
        "███████ ██    ██ ███    ██ ████████ ██   ██",
        "██       ██  ██  ████   ██    ██    ██   ██",
        "███████   ████   ██ ██  ██    ██    ███████",
        "     ██    ██    ██  ██ ██    ██    ██   ██",
        "███████    ██    ██   ████    ██    ██   ██",
    };

    private static void DrawMainMenuFancy(List<MenuEntry> entries, int selected)
    {
        var f = new Frame(80);
        int cw = f.ContentWidth;

        var hints = new List<(string, string)> { ("↑↓", "Move"), ("Enter", "Open"), ("0-3", "Jump") };
        if (client.GetCurrentSong() != null) hints.Add(("Tab", "Now playing"));
        hints.Add(("Esc", "Exit"));
        List<string> hintLines = Ui.LayoutHints(cw, hints);

        // the big logo only when the window is large enough
        bool roomy = f.Height >= 20 + entries.Count;
        bool bigLogo = cw >= Logo[0].Length + 2 && roomy;

        f.Blank(roomy ? 2 : 1);
        if (bigLogo)
        {
            string logoPad = new string(' ', (cw - Logo[0].Length) / 2);
            for (int row = 0; row < Logo.Length; row++)
            {
                f.Indent().Append(logoPad);
                // diagonal gradient: shifts a little per row
                for (int col = 0; col < Logo[row].Length; col++)
                {
                    char ch = Logo[row][col];
                    if (ch != ' ')
                        f.Append(Ui.Fg(Ui.Gradient((col + row * 2) / (double)(Logo[row].Length + 8))));
                    f.Append(ch);
                }
                f.EndLine();
            }
        }
        else
        {
            f.Indent().Append(Ui.Bold);
            string title = "♫  S Y N T H";
            f.Append(new string(' ', (cw - title.Length) / 2));
            Ui.AppendGradient(f.Line, title);
            f.EndLine();
        }

        f.Blank();
        f.Indent().Append(Ui.Fg(Ui.Muted)).Append(Ui.Center("your music  ·  right in the terminal", cw));
        f.EndLine();
        f.Blank(roomy ? 2 : 1);

        // ---- menu entries ----
        int menuWidth = Math.Min(cw, 50);
        string menuPad = new string(' ', (cw - menuWidth) / 2);
        int labelWidth = 14;
        int detailWidth = Math.Max(0, menuWidth - 2 - 3 - 2 - labelWidth - 2);

        for (int i = 0; i < entries.Count; i++)
        {
            MenuEntry entry = entries[i];
            bool isSelected = i == selected;
            bool isExit = entry.Run == null;

            f.Indent().Append(menuPad);
            if (isSelected) f.Append(Ui.Bg(Ui.Selection));
            f.Append(isSelected ? Ui.Fg(Ui.Accent) + Ui.Bold + "► " + Ui.NoBold : "  ");
            f.Append(Ui.Fg(isSelected ? Ui.Accent : Ui.Faint)).Append($"[{entry.Key}]").Append("  ");
            f.Append(Ui.Fg(isExit ? Ui.Bad : Ui.Text));
            if (isSelected) f.Append(Ui.Bold);
            f.Append(Ui.Fit(entry.Label, labelWidth)).Append(Ui.NoBold).Append("  ");
            f.Append(Ui.Fg(Ui.Muted)).Append(Ui.Fit(entry.Detail, detailWidth, alignRight: true));
            f.EndLine();
            if (roomy && f.Height >= 28) f.Blank();
        }

        Ui.AppendFooter(f, hintLines, $"Logged in as {client.ActiveUser.Name}");
        f.Present();
    }

    private static void DrawMainMenuPlain(List<MenuEntry> entries)
    {
        Console.Clear();
        Console.WriteLine("Synth Music Player");
        Console.WriteLine("------------------");
        foreach (MenuEntry entry in entries)
        {
            string label = entry.Run == null ? "Exit  ([Esc] also exits)" : entry.Label;
            Console.WriteLine($"[{entry.Key}] {label}");
        }
        Console.Write("Choose: ");
    }

    // --------------
    // SONGS MENU
    // --------------

    private static void HandleSongsMenu()
    {
        BrowseList.Show(
            "All Songs",
            query => client.Songs.Where(song => MatchesSong(song, query)).ToList(),
            song => new[] { song.Title, string.Join(", ", song.Artists), FormatDuration(song.Duration) },
            song =>
            {
                PlayAndShow(song, "All songs", () => client.Songs);
                return false;
            },
            selectLabel: "Play",
            onAction: (song, key) =>
            {
                if (key == ConsoleKey.I)
                    AddSongToPlaylist(song);
            },
            actionHints: new[] { ("I", "Add to playlist") },
            emptyMessage: "No songs in the library.");
    }

    // plays the song as part of a list, so "Next" continues in that list
    private static void PlayAndShow(Song song, string queueName, Func<IReadOnlyList<Song>> queue)
    {
        client.PlayFrom(queueName, queue, song);
        NowPlayingScreen.Show(client);
    }

    private static bool MatchesSong(Song song, string query) =>
        string.IsNullOrEmpty(query) ||
        $"{song.Title} {string.Join(" ", song.Artists)}".Contains(query, StringComparison.OrdinalIgnoreCase);

    private static string FormatDuration(double seconds) => TimeFormat.Format(seconds);

    private static string SongCount(Playlist playlist)
    {
        int count = playlist.ShowPlayables().Count;
        return count == 1 ? "1 song" : $"{count} songs";
    }

    private static void AddSongToPlaylist(Song song)
    {
        if (client.Playlists.Count == 0)
        {
            Ui.Notify("You have no playlists yet - create one in Playlists (C).", error: true);
            return;
        }

        BrowseList.Show(
            $"Add \"{song.Title}\" to playlist",
            query => client.Playlists.Where(playlist => playlist.Title.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList(),
            playlist => new[] { playlist.Title, SongCount(playlist) },
            playlist =>
            {
                playlist.Add(song);
                Ui.Notify($"Added \"{song.Title}\" to {playlist.Title}");
                return true;
            },
            selectLabel: "Add here");
    }

    private static void AddSongToPlaylist(Playlist playlist)
    {
        BrowseList.Show(
            $"Add a song to {playlist.Title}",
            query => client.Songs.Where(song => MatchesSong(song, query)).ToList(),
            song => new[] { song.Title, string.Join(", ", song.Artists), FormatDuration(song.Duration) },
            song =>
            {
                playlist.Add(song);
                Ui.Notify($"Added \"{song.Title}\" to {playlist.Title}");
                return true;
            },
            selectLabel: "Add");
    }

    // ----------------------------
    // PLAYLIST MENU
    // ----------------------------

    private static void HandlePlaylistMenu()
    {
        BrowseList.Show(
            "Playlists",
            query => client.Playlists.Where(playlist => playlist.Title.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList(),
            playlist => new[] { playlist.Title, SongCount(playlist) },
            playlist =>
            {
                HandlePlaylistDetailMenu(playlist);
                return false;
            },
            selectLabel: "Open",
            onAction: (playlist, key) =>
            {
                if (key == ConsoleKey.C)
                    CreatePlaylist();
                else if (key == ConsoleKey.Delete)
                    DeletePlaylist(playlist);
            },
            actionHints: new[] { ("C", "Create"), ("Del", "Delete") },
            onEmptyAction: key =>
            {
                if (key == ConsoleKey.C)
                    CreatePlaylist();
            },
            emptyMessage: "No playlists yet - press C to create one.");
    }

    private static void CreatePlaylist()
    {
        string? title = Ui.Prompt("New playlist", "Name of the new playlist:");
        if (string.IsNullOrWhiteSpace(title))
            return;

        client.CreatePlaylist(title.Trim());
        Ui.Notify($"Created playlist \"{title.Trim()}\"");
    }

    private static void DeletePlaylist(Playlist playlist)
    {
        if (!Ui.Confirm("Delete playlist", $"Delete \"{playlist.Title}\"? This cannot be undone.", "Delete"))
            return;

        int index = client.Playlists.ToList().IndexOf(playlist);
        if (index >= 0)
        {
            client.RemovePlaylist(index + 1);
            Ui.Notify($"Deleted playlist \"{playlist.Title}\"");
        }
    }

    private static void HandlePlaylistDetailMenu(Playlist playlist)
    {
        BrowseList.Show(
            playlist.Title,
            query => playlist.ShowPlayables().OfType<Song>()
                .Where(song => MatchesSong(song, query)).ToList(),
            song => new[] { song.Title, string.Join(", ", song.Artists), FormatDuration(song.Duration) },
            song =>
            {
                PlayAndShow(song, playlist.Title, () => playlist.ShowPlayables().OfType<Song>().ToList());
                return false;
            },
            selectLabel: "Play",
            onAction: (song, key) =>
            {
                if (key == ConsoleKey.I)
                    AddSongToPlaylist(playlist);
                else if (key == ConsoleKey.Delete)
                {
                    playlist.Remove(song);
                    Ui.Notify($"Removed \"{song.Title}\" from {playlist.Title}");
                }
            },
            actionHints: new[] { ("I", "Add song"), ("Del", "Remove") },
            onEmptyAction: key =>
            {
                if (key == ConsoleKey.I)
                    AddSongToPlaylist(playlist);
            },
            emptyMessage: "This playlist is empty - press I to add songs.");
    }
}
