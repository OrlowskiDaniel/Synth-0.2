using System;
using System.Collections.Generic;
using System.Text;

namespace Synth
{
    internal class Playlist
    {
        public string Name { get; set; }
        public List<Song> Songs { get; set; }

        public Playlist(string name)
        {
            Name = name;
            Songs = new List<Song>();
        }

        public void AddSong(Song song)
        {
            Songs.Add(song);
            Console.WriteLine($"Added '{song.Title}' to {Name}");
        }

        public void RemoveSong(Song song)
        {
            Songs.Remove(song);
            Console.WriteLine($"Removed '{song.Title}' from {Name}");
        }

        public override string ToString()
        {
            return $"{Name} ({Songs.Count} songs)";
        }
    }
}