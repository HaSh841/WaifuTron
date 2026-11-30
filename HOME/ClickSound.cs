using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace WaifuTron.HOME
{
    // Plays a click sound effect when a menu item is clicked.
    //
    // Put your sound files (.wav or .mp3) in RESOURCES\CLICK_SFX. If there is more than one,
    // a random one plays on each click. Uses the built-in Windows media player (winmm),
    // so no extra packages are needed.
    internal sealed class ClickSound : IDisposable
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int mciSendString(string command, StringBuilder? returnString,
                                                int returnLength, IntPtr callback);

        private readonly List<string> aliases = new List<string>();
        private readonly Random rng = new Random();
        private string? lastAlias;
        private int volume = 1000;   // MCI volume 0..1000 (set from the SFx slider of the MENU page)

        public ClickSound(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return;

                int n = 0;
                foreach (string file in Directory.GetFiles(folder))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    string type;
                    if (ext == ".wav") type = "waveaudio";
                    else if (ext == ".mp3") type = "mpegvideo";
                    else continue;

                    // open each file once up front so playing it later is instant
                    string alias = "waifusfx" + n;
                    int result = mciSendString(
                        $"open \"{file}\" type {type} alias {alias}", null, 0, IntPtr.Zero);
                    if (result == 0)
                    {
                        aliases.Add(alias);
                        n++;
                    }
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
            volume = (int)Math.Round(1000f * Math.Max(0f, Math.Min(1f, value)));
        }

        public void Play()
        {
            if (aliases.Count == 0) return;
            try
            {
                string alias = aliases[rng.Next(aliases.Count)];
                lastAlias = alias;
                mciSendString($"setaudio {alias} volume to {volume}", null, 0, IntPtr.Zero);
                mciSendString($"play {alias} from 0", null, 0, IntPtr.Zero);
            }
            catch { /* ignore */ }
        }

        // True while the last click sound is still playing (used so closing the app doesn't cut it off)
        public bool IsPlaying()
        {
            if (lastAlias == null) return false;
            try
            {
                var mode = new StringBuilder(64);
                mciSendString($"status {lastAlias} mode", mode, mode.Capacity, IntPtr.Zero);
                return mode.ToString() == "playing";
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            foreach (string alias in aliases)
            {
                try { mciSendString($"close {alias}", null, 0, IntPtr.Zero); }
                catch { /* ignore */ }
            }
            aliases.Clear();
        }
    }
}