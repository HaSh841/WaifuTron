using System;
using System.Collections.Generic;
using System.IO;
using NAudio.Wave;

namespace WaifuTron.HOME
{
    // Background music. Plays every .wav / .mp3 in RESOURCES\BGM, one after another
    // (random order), and starts over after the last one.
    //
    //   SetFade(0..1)   : the fade-in at start / fade-out at exit
    //   SetMaster(0..1) : the BGM slider of the MENU page
    //   maxVolume       : the loudest the music ever gets (HomeScene.BgmVolume)
    internal sealed class BgmPlayer : IDisposable
    {
        private readonly List<string> tracks = new List<string>();
        private readonly float maxVolume;

        private AudioFileReader? reader;
        private WaveOutEvent? output;
        private int index = -1;
        private float fade;          // 0 = silent ... 1 = full (starts silent, HomeScene fades it in)
        private float master = 1f;   // 0..1 from the MENU slider
        private bool disposed;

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
        }

        // Starts playing (silently - the volume follows SetFade)
        public void Start()
        {
            if (tracks.Count == 0 || disposed) return;
            PlayNext();
        }

        public void SetFade(float value)
        {
            fade = Math.Max(0f, Math.Min(1f, value));
            ApplyVolume();
        }

        public void SetMaster(float value)
        {
            master = Math.Max(0f, Math.Min(1f, value));
            ApplyVolume();
        }

        // the volume that is really applied
        private float Gain => maxVolume * Loudness.FromSlider(master) * Loudness.FromSlider(fade);

        private void ApplyVolume()
        {
            if (reader != null) reader.Volume = Gain;
        }

        private void PlayNext()
        {
            CloseCurrent();

            for (int tries = 0; tries < tracks.Count; tries++)
            {
                index = (index + 1) % tracks.Count;
                try
                {
                    reader = new AudioFileReader(tracks[index]) { Volume = Gain };
                    output = new WaveOutEvent();
                    output.PlaybackStopped += Output_PlaybackStopped;
                    output.Init(reader);
                    output.Play();
                    return;
                }
                catch
                {
                    CloseCurrent();   // this file can't be played: try the next one
                }
            }
        }

        // the song ended on its own: start the next one
        private void Output_PlaybackStopped(object? sender, StoppedEventArgs e)
        {
            if (disposed) return;
            PlayNext();
        }

        private void CloseCurrent()
        {
            WaveOutEvent? o = output;
            AudioFileReader? r = reader;
            output = null;
            reader = null;

            if (o != null)
            {
                o.PlaybackStopped -= Output_PlaybackStopped;   // so stopping it ourselves doesn't skip a song
                try { o.Stop(); } catch { }
                try { o.Dispose(); } catch { }
            }
            try { r?.Dispose(); } catch { }
        }

        public void Dispose()
        {
            disposed = true;
            CloseCurrent();
        }
    }
}