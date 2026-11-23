using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Synth
{
    internal static class DataLoader
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase) { ".mp3", ".wav", ".mp4" };

        public static (List<User> users, List<Album> albums, List<Song> songs) Load(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
                throw new ArgumentException("A folder path is required.", nameof(folderPath));

            var root = new DirectoryInfo(Path.GetFullPath(folderPath));
            if (!root.Exists)
                throw new DirectoryNotFoundException($"The folder does not exist: {root.FullName}");

            var owner = new SuperUser("Listener");
            var songs = new List<Song>();
            var artist = new Artist("Unknown Artist");
            Type? playerType = Type.GetTypeFromProgID("WMPlayer.OCX");
            if (playerType == null)
                throw new InvalidOperationException("Windows Media Player COM component is not registered.");

            dynamic wmp = Activator.CreateInstance(playerType)
                ?? throw new InvalidOperationException("Windows Media Player COM component could not be activated.");

            List<Song> LoadDirectory(DirectoryInfo directory, bool isRoot)
            {
                var directorySongs = new List<Song>();

                foreach (var file in GetFiles(directory))
                {
                    if (!SupportedExtensions.Contains(file.Extension))
                        continue;

                    double duration;
                    try
                    {
                        duration = wmp.newMedia(file.FullName).duration;
                    }
                    catch (COMException exception)
                    {
                        Console.Error.WriteLine(
                            $"Could not read duration for \"{file.FullName}\": {exception.Message}");
                        duration = 0;
                    }

                    var song = new Song(
                        Path.GetFileNameWithoutExtension(file.Name),
                        new List<Artist> { artist },
                        duration,
                        Genres.Unknown,
                        file.FullName);
                    songs.Add(song);
                    directorySongs.Add(song);
                }

                Playlist? playlist = null;
                if (!isRoot)
                {
                    string title = Path.GetRelativePath(root.FullName, directory.FullName);
                    playlist = owner.CreatePlayList(title);
                    foreach (var song in directorySongs)
                        playlist.Add(song);
                }

                foreach (var childDirectory in GetDirectories(directory))
                {
                    var childSongs = LoadDirectory(childDirectory, false);
                    if (playlist != null)
                    {
                        foreach (var song in childSongs)
                            playlist.Add(song);
                    }
                    directorySongs.AddRange(childSongs);
                }

                return directorySongs;
            }

            LoadDirectory(root, true);

            var users = new List<User> { owner };
            var albums = new List<Album>();
            return (users, albums, songs);
        }

        private static List<FileInfo> GetFiles(DirectoryInfo directory)
        {
            try
            {
                return directory.EnumerateFiles()
                    .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception exception) when (
                exception is IOException ||
                exception is UnauthorizedAccessException)
            {
                Console.Error.WriteLine(
                    $"Could not scan files in \"{directory.FullName}\": {exception.Message}");
                return new List<FileInfo>();
            }
        }

        private static List<DirectoryInfo> GetDirectories(DirectoryInfo directory)
        {
            try
            {
                return directory.EnumerateDirectories()
                    .Where(child => (child.Attributes & FileAttributes.ReparsePoint) == 0)
                    .OrderBy(child => child.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception exception) when (
                exception is IOException ||
                exception is UnauthorizedAccessException)
            {
                Console.Error.WriteLine(
                    $"Could not scan subfolders in \"{directory.FullName}\": {exception.Message}");
                return new List<DirectoryInfo>();
            }
        }
    }
}
