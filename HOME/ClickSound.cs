using System;
using System.Collections.Generic;
using System.IO;

namespace WaifuTron.HOME
{
    // Plays a click sound when a menu item is clicked.
    // Put .wav / .mp3 files in RESOURCES\CLICK_SFX. With several files, a random one plays.
    // The volume follows the SFX slider of the MENU page.
    internal sealed class ClickSound : IDisposable
    {
        private readonly List<string> files = new List<string>();
        private readonly Random rng = new Random();
        private readonly OneShotPlayer player = new OneShotPlayer();
        private float volume = 1f;   // 0..1 (the SFX slider)

        public ClickSound(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                foreach (string file in Directory.GetFiles(folder))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext == ".wav" || ext == ".mp3") files.Add(file);
                }
            }
            catch
            {
                // no sound is better than a crash
            }
        }

        // 0..1
        public void SetVolume(float value)
        {
            volume = Math.Max(0f, Math.Min(1f, value));
        }

        public void Play()
        {
            if (files.Count == 0) return;
            player.Play(files[rng.Next(files.Count)], Loudness.FromSlider(volume));
        }

        // True while a click sound is still playing (so closing the app doesn't cut it off)
        public bool IsPlaying() => player.IsPlaying;

        public void Dispose() => player.Dispose();
    }
}