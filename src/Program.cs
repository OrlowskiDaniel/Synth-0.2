using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Synth;

internal class Program
{
    // one Client for the whole app
    static Client client;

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

        while (true)
        {
            Console.Clear();
            Console.WriteLine("Synth Music Player");
            Console.WriteLine("------------------");
            Console.WriteLine("[1] All songs");
            Console.WriteLine("[2] Playlists");
            Console.WriteLine("[0] or [Esc] Exit");
            Console.Write("Choose: ");

            switch (Console.ReadKey(intercept: true).Key)
            {
                case ConsoleKey.D1:
                case ConsoleKey.NumPad1:
                    HandleSongsMenu();
                    break;
                case ConsoleKey.D2:
                case ConsoleKey.NumPad2:
                    HandlePlaylistMenu();
                    break;
                case ConsoleKey.D0:
                case ConsoleKey.NumPad0:
                case ConsoleKey.Escape:
                    Console.WriteLine("\nGoodbye!");
                    return;
            }
        }
    }

    // --------------
    // SONGS MENU
    // --------------

    private static void HandleSongsMenu()
    {
        BrowseItems(
            "All Songs",
            query => client.Songs.Where(song => MatchesSong(song, query)).ToList(),
            song => $"{song.Title}  |  {string.Join(", ", song.Artists)}  |  {FormatDuration(song.Duration)}",
            song =>
            {
                client.CurrentlyPlaying = song;
                client.Play();
                HandleNowPlayingScreen();
                return false;
            },
            (song, key) =>
            {
                if (key == ConsoleKey.I)
                    AddSongToPlaylist(song);
            },
            "I add to playlist");
    }

    private const int ItemsPerPage = 18;

    private static void BrowseItems<T>(
        string title,
        Func<string, List<T>> getFilteredItems,
        Func<T, string> getLabel,
        Func<T, bool> onSelect,
        Action<T, ConsoleKey>? onAction = null,
        string actionHint = "",
        Action<ConsoleKey>? onEmptyAction = null)
    {
        string query = "";
        int selectedIndex = 0;

        while (true)
        {
            List<T> items = getFilteredItems(query);
            if (selectedIndex >= items.Count)
                selectedIndex = Math.Max(0, items.Count - 1);

            int page = selectedIndex / ItemsPerPage;
            int pageCount = Math.Max(1, (int)Math.Ceiling(items.Count / (double)ItemsPerPage));
            Console.Clear();
            Console.WriteLine($"-- {title} --");
            Console.WriteLine(string.IsNullOrEmpty(query) ? "Search: (off)" : $"Search: {query}");
            Console.WriteLine();

            if (items.Count == 0)
            {
                Console.WriteLine(string.IsNullOrEmpty(query) ? "No items found." : "No matching items.");
            }
            else
            {
                int startIndex = page * ItemsPerPage;
                int endIndex = Math.Min(startIndex + ItemsPerPage, items.Count);
                for (int i = startIndex; i < endIndex; i++)
                {
                    string row = $"{i + 1,3}. {getLabel(items[i])}";
                    if (i == selectedIndex)
                    {
                        Console.BackgroundColor = ConsoleColor.DarkCyan;
                        Console.ForegroundColor = ConsoleColor.White;
                        Console.WriteLine($"> {row}");
                        Console.ResetColor();
                    }
                    else
                    {
                        Console.WriteLine($"  {row}");
                    }
                }
            }

            Console.WriteLine($"\nPage {page + 1} / {pageCount}  |  {items.Count} item(s)");
            Console.WriteLine("W/Up: move up   S/Down: move down   A/Left: previous page   D/Right: next page");
            Console.WriteLine("\\: search   Enter: select   Esc: back" + (string.IsNullOrEmpty(actionHint) ? "" : $"   {actionHint}"));

            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Escape)
                return;

            if (key.Key == ConsoleKey.UpArrow || char.ToLowerInvariant(key.KeyChar) == 'w')
            {
                selectedIndex = items.Count == 0 ? 0 : Math.Max(0, selectedIndex - 1);
            }
            else if (key.Key == ConsoleKey.DownArrow || char.ToLowerInvariant(key.KeyChar) == 's')
            {
                selectedIndex = items.Count == 0 ? 0 : Math.Min(items.Count - 1, selectedIndex + 1);
            }
            else if (key.Key == ConsoleKey.LeftArrow || char.ToLowerInvariant(key.KeyChar) == 'a')
            {
                selectedIndex = items.Count == 0 ? 0 : Math.Max(0, selectedIndex - ItemsPerPage);
            }
            else if (key.Key == ConsoleKey.RightArrow || char.ToLowerInvariant(key.KeyChar) == 'd')
            {
                selectedIndex = items.Count == 0 ? 0 : Math.Min(items.Count - 1, selectedIndex + ItemsPerPage);
            }
            else if (key.Key == ConsoleKey.Oem5 || key.KeyChar == '\\')
            {
                string? newQuery = ReadSearchQuery(query);
                if (newQuery != null)
                {
                    query = newQuery;
                    selectedIndex = 0;
                }
            }
            else if (key.Key == ConsoleKey.Enter && items.Count > 0)
            {
                if (onSelect(items[selectedIndex]))
                    return;
            }
            else if (items.Count > 0 && onAction != null)
            {
                onAction(items[selectedIndex], key.Key);
            }
            else if (items.Count == 0 && onEmptyAction != null)
            {
                onEmptyAction(key.Key);
            }
        }
    }

    private static string? ReadSearchQuery(string currentQuery)
    {
        string query = currentQuery;
        Console.Clear();
        Console.Write("Search (Enter applies, Esc cancels): ");
        Console.Write(query);
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Escape)
                return null;
            if (key.Key == ConsoleKey.Enter)
                return query;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (query.Length > 0)
                {
                    query = query[..^1];
                    Console.Write("\b \b");
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                query += key.KeyChar;
                Console.Write(key.KeyChar);
            }
        }
    }

    private static bool MatchesSong(Song song, string query) =>
        string.IsNullOrEmpty(query) ||
        $"{song.Title} {string.Join(" ", song.Artists)}".Contains(query, StringComparison.OrdinalIgnoreCase);

    private static string FormatDuration(double seconds) =>
        TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"mm\:ss");

    private static void AddSongToPlaylist(Song song)
    {
        BrowseItems(
            $"Add {song.Title} to playlist",
            query => client.Playlists.Where(playlist => playlist.Title.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList(),
            playlist => $"{playlist.Title} ({playlist.ShowPlayables().Count} songs)",
            playlist =>
            {
                playlist.Add(song);
                return true;
            });
    }

    private static void AddSongToPlaylist(Playlist playlist)
    {
        BrowseItems(
            $"Add a song to {playlist.Title}",
            query => client.Songs.Where(song => MatchesSong(song, query)).ToList(),
            song => $"{song.Title}  |  {FormatDuration(song.Duration)}",
            song =>
            {
                playlist.Add(song);
                return true;
            });
    }

    // ----------------------------
    // NOW PLAYING SCREEN
    // ----------------------------

    private static void HandleNowPlayingScreen()
    {
        while (true)
        {
            Console.Clear();

            var song = client.GetCurrentSong();
            if (song == null) return;

            string status = client.IsPaused ? "[PAUSED]" : "[PLAYING]";

            Console.WriteLine("── Now Playing ──────────────────────────────");
            Console.WriteLine($"  Title  : {song.Title}");
            Console.WriteLine($"  Artist : {string.Join(", ", song.Artists)}");
            Console.WriteLine($"  Genre  : {song.SongGenre}");
            Console.WriteLine($"  Status : {status}");
            Console.WriteLine($"  Time   : {client.GetCurrentSongTime()}");
            Console.WriteLine("─────────────────────────────────────────────");
            Console.WriteLine("\n[P] Pause    [R] Resume    [S] Stop    [N] Next    [Esc] Back");
            Console.Write("-> ");

            // wait 5 seconds before refreshing the time display
            int waited = 0;
            while (!Console.KeyAvailable && waited < 100)
            {
                Thread.Sleep(50);
                waited++;
            }

            if (!Console.KeyAvailable) continue; // redraw (time update)

            ConsoleKeyInfo key = Console.ReadKey(intercept: true);

            switch (char.ToLowerInvariant(key.KeyChar))
            {
                case 'p':
                    client.Pause();
                    break;
                case 'r':
                    client.Resume();
                    break;
                case 's':
                    client.Stop();
                    break;
                case 'n':
                    client.NextSong();
                    break;
            }

            if (key.Key == ConsoleKey.Escape)
                return;
        }
    }

    // ----------------------------
    // PLAYLIST MENU
    // ----------------------------

    private static void HandlePlaylistMenu()
    {
        BrowseItems(
            "Playlists",
            query => client.Playlists.Where(playlist => playlist.Title.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList(),
            playlist => $"{playlist.Title} ({playlist.ShowPlayables().Count} songs)",
            playlist =>
            {
                HandlePlaylistDetailMenu(playlist);
                return false;
            },
            (playlist, key) =>
            {
                if (key == ConsoleKey.C)
                    CreatePlaylist();
                else if (key == ConsoleKey.Delete)
                    DeletePlaylist(playlist);
            },
            "C create   Delete remove",
            key =>
            {
                if (key == ConsoleKey.C)
                    CreatePlaylist();
            });
    }

    private static void CreatePlaylist()
    {
        Console.Clear();
        Console.Write("New playlist name (leave blank to cancel): ");
        string? title = Console.ReadLine();
        if (!string.IsNullOrWhiteSpace(title))
            client.CreatePlaylist(title.Trim());
    }

    private static void DeletePlaylist(Playlist playlist)
    {
        Console.Clear();
        Console.Write($"Delete '{playlist.Title}'? This cannot be undone. (Y/N): ");
        if (Console.ReadKey(intercept: true).Key != ConsoleKey.Y)
            return;

        int index = client.Playlists.ToList().IndexOf(playlist);
        if (index >= 0)
            client.RemovePlaylist(index + 1);
    }

    private static void HandlePlaylistDetailMenu(Playlist playlist)
    {
        BrowseItems(
            playlist.Title,
            query => playlist.ShowPlayables().OfType<Song>()
                .Where(song => MatchesSong(song, query)).ToList(),
            song => $"{song.Title}  |  {FormatDuration(song.Duration)}",
            song =>
            {
                client.CurrentlyPlaying = song;
                client.Play();
                HandleNowPlayingScreen();
                return false;
            },
            (song, key) =>
            {
                if (key == ConsoleKey.I)
                    AddSongToPlaylist(playlist);
                else if (key == ConsoleKey.Delete)
                    playlist.Remove(song);
            },
            "I add song   Delete remove");
    }
}