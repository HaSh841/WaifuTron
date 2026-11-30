using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace WaifuTron.HOME
{
    // Background music. Plays every .wav / .mp3 in RESOURCES\BGM, one after another
    // (in a random order), and starts over when the last one ends.
    //
    // The volume is controlled from outside with SetFade(0..1), so the music can fade in
    // together with the screen. maxVolume (0..1) is the loudest it ever gets.
    // Uses the built-in Windows media player (winmm), so no extra packages are needed.
    internal sealed class BgmPlayer : IDisposable
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int mciSendString(string command, StringBuilder? returnString,
                                                int returnLength, IntPtr callback);

        private const string Alias = "waifubgm";

        private readonly List<string> tracks = new List<string>();
        private readonly System.Windows.Forms.Timer watcher =
            new System.Windows.Forms.Timer { Interval = 500 };
        private readonly float maxVolume;

        private int index = -1;
        private bool isOpen;
        private float fade;          // 0 = silent ... 1 = full (set by SetFade)
        private float master = 1f;   // 0..1 volume setting from the MENU page (set by SetMaster)
        private int lastVolume = -1;

        public BgmPlayer(string folder, float maxVolume)
        {
            this.maxVolume = Math.Max(0f, Math.Min(1f, maxVolume));

            try
            {
                if (Directory.Exists(folder))
                {
                    foreach (string file in Directory.GetFiles(folder))
                    {
                        string ext = Path.GetExtension(file).ToLowerInvariant();
                        if (ext == ".wav" || ext == ".mp3") tracks.Add(file);
                    }
                }
            }
            catch { /* unreadable folder: just no music */ }

            // shuffle so the order is different every run
            var rng = new Random();
            for (int i = tracks.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (tracks[i], tracks[j]) = (tracks[j], tracks[i]);
            }

            watcher.Tick += Watcher_Tick;
        }

        // Starts playing (silently - the volume follows SetFade)
        public void Start()
        {
            if (tracks.Count == 0) return;
            PlayNext();
            watcher.Start();
        }

        // 0 = silent, 1 = full music volume
        public void SetFade(float value)
        {
            fade = Math.Max(0f, Math.Min(1f, value));
            ApplyVolume();
        }

        // 0..1, the BGM slider of the MENU page
        public void SetMaster(float value)
        {
            master = Math.Max(0f, Math.Min(1f, value));
            ApplyVolume();
        }

        private void ApplyVolume()
        {
            if (!isOpen) return;

            int v = (int)Math.Round(1000f * maxVolume * fade * master);   // MCI volume is 0..1000
            if (v == lastVolume) return;
            lastVolume = v;
            mciSendString($"setaudio {Alias} volume to {v}", null, 0, IntPtr.Zero);
        }

        private void PlayNext()
        {
            CloseCurrent();

            for (int tries = 0; tries < tracks.Count; tries++)
            {
                index = (index + 1) % tracks.Count;
                string file = tracks[index];
                string type = Path.GetExtension(file).ToLowerInvariant() == ".mp3" ? "mpegvideo" : "waveaudio";

                if (mciSendString($"open \"{file}\" type {type} alias {Alias}", null, 0, IntPtr.Zero) != 0)
                    continue;   // this file can't be opened: try the next one

                isOpen = true;
                lastVolume = -1;
                ApplyVolume();                                             // set the volume BEFORE playing
                mciSendString($"play {Alias} from 0", null, 0, IntPtr.Zero);
                lastVolume = -1;
                ApplyVolume();                                             // and once more, to be sure
                return;
            }
        }

        // When a song ends, start the next one
        private void Watcher_Tick(object? sender, EventArgs e)
        {
            if (!isOpen) return;

            var mode = new StringBuilder(64);
            mciSendString($"status {Alias} mode", mode, mode.Capacity, IntPtr.Zero);
            if (mode.ToString() == "stopped") PlayNext();
        }

        private void CloseCurrent()
        {
            if (!isOpen) return;
            mciSendString($"stop {Alias}", null, 0, IntPtr.Zero);
            mciSendString($"close {Alias}", null, 0, IntPtr.Zero);
            isOpen = false;
        }

        public void Dispose()
        {
            watcher.Stop();
            watcher.Dispose();
            CloseCurrent();
        }
    }
}