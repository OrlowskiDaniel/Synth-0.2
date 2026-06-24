using System;
using System.Collections.Generic;
using System.Text;

namespace Synth
{
    internal class Person
    {
        public string Naam;
        public List<Playlist> Playlists = new List<Playlist>();
        public List<Person> Friends = new List<Person>();

        public Person(string naam)
        {
            Naam = naam;
        }

        public void CreatePlaylist(string name)
        {
            Playlist newPlaylist = new Playlist(name);
            Playlists.Add(newPlaylist);
            Console.WriteLine($"Playlist '{name}' created!");
        }

        public void ShowPlaylists()
        {
            Console.Clear();
            Console.WriteLine("=================================");
            Console.WriteLine("          MY PLAYLISTS");
            Console.WriteLine("=================================\n");

            for (int i = 0; i < Playlists.Count; i++)
            {
                Console.WriteLine($"[{i + 1}] {Playlists[i]}");
            }

            Console.WriteLine("\n------------ ACTIONS ------------");
            Console.WriteLine("[N] New Playlist");
            Console.WriteLine("[0] Exit");
            Console.Write("\nChoice: ");
        }
    }
}