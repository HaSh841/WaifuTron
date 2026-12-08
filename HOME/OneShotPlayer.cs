using System;
using System.Collections.Generic;
using NAudio.Wave;

namespace WaifuTron.HOME
{
    // Turns a 0..1 slider / fade value into the loudness that is really applied.
    // Squaring it makes the sliders feel natural: 50% is clearly quieter, not just a little.
    internal static class Loudness
    {
        public static float FromSlider(float v01)
        {
            v01 = Math.Max(0f, Math.Min(1f, v01));
            return v01 * v01;
        }
    }

    // Plays short sounds (clicks, voice lines) with a real volume. Several can overlap.
    internal sealed class OneShotPlayer : IDisposable
    {
        private sealed class Voice
        {
            public WaveOutEvent Output = null!;
            public AudioFileReader Reader = null!;
        }

        private readonly List<Voice> voices = new List<Voice>();

        // true while at least one sound is still playing
        public bool IsPlaying => voices.Count > 0;

        public void Play(string file, float gain)
        {
            AudioFileReader? reader = null;
            WaveOutEvent? output = null;
            Voice? voice = null;
            try
            {
                reader = new AudioFileReader(file) { Volume = Math.Max(0f, Math.Min(1f, gain)) };
                output = new WaveOutEvent();
                voice = new Voice { Output = output, Reader = reader };

                Voice v = voice;
                output.PlaybackStopped += (s, e) => Remove(v);

                output.Init(reader);
                voices.Add(voice);
                output.Play();
            }
            catch
            {
                if (voice != null) voices.Remove(voice);
                try { output?.Dispose(); } catch { }
                try { reader?.Dispose(); } catch { }
            }
        }

        private void Remove(Voice v)
        {
            if (!voices.Remove(v)) return;
            try { v.Output.Dispose(); } catch { }
            try { v.Reader.Dispose(); } catch { }
        }

        public void Dispose()
        {
            foreach (Voice v in voices.ToArray())
            {
                try { v.Output.Stop(); } catch { }
                Remove(v);
            }
            voices.Clear();
        }
    }
}