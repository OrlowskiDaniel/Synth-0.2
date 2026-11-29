using System;

namespace Synth
{
    // MusicPlayer is responsible for ALL audio playback.
    // Client just calls MusicPlayer.Play(song), .Pause(), .Next()
    internal class MusicPlayer
    {
        private readonly dynamic _wmp;

        // song that is currently loaded
        public Song CurrentSong { get; private set; }

        // tracks whether playback is paused
        public bool IsPaused { get; private set; }

        public MusicPlayer()
        {
            Type? playerType = Type.GetTypeFromProgID("WMPlayer.OCX");
            if (playerType == null)
                throw new InvalidOperationException("Windows Media Player COM component is not registered.");

            _wmp = Activator.CreateInstance(playerType)
                ?? throw new InvalidOperationException("Windows Media Player COM component could not be activated.");
        }

        // load a new song and start playing it immediately
        public void Play(Song song)
        {
            CurrentSong = song;
            IsPaused = false;
            _wmp.URL = song.FilePath;
            _wmp.controls.play();
        }

        // pause the current song
        public void Pause()
        {
            if (CurrentSong == null) return;
            _wmp.controls.pause();
            IsPaused = true;
        }

        // resume after a pause
        public void Resume()
        {
            if (CurrentSong == null) return;
            _wmp.controls.play();
            IsPaused = false;
        }

        // stop playback entirely
        public void Stop()
        {
            _wmp.controls.stop();
            IsPaused = false;
        }

        // current playback position in seconds
        public double GetPosition()
        {
            if (CurrentSong == null) return 0;
            return _wmp.controls.currentPosition;
        }

        // returns a formatted string like "00:01:23 / 00:03:45"
        public string GetTimeDisplay()
        {
            if (CurrentSong == null) return "";

            double current = _wmp.controls.currentPosition;
            string currentStr = TimeSpan.FromSeconds(current).ToString(@"hh\:mm\:ss");
            string totalStr = TimeSpan.FromSeconds(CurrentSong.Duration).ToString(@"hh\:mm\:ss");

            return $"{currentStr} / {totalStr}";
        }
    }
}