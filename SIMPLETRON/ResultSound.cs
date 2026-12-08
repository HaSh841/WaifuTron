using System;
using System.IO;
using WaifuTron.HOME;
using WaifuTron.MENU;

namespace WaifuTron.SIMPLETRON
{
    // Plays one voice line when a Simpletron program FAILS and another when it RUNS successfully.
    //
    // Put two files in RESOURCES\SIMPLETRON_SFX (.wav or .mp3):
    //     error_sfx.wav     -> syntax error / bad input / runtime error
    //     success_sfx.wav   -> the program reached HALT (43) normally
    // The volume follows the SFX slider of the MENU page.
    internal sealed class ResultSound : IDisposable
    {
        private readonly OneShotPlayer player = new OneShotPlayer();
        private string? errorFile;
        private string? successFile;

        public ResultSound(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                errorFile = Find(folder, "error_sfx");
                successFile = Find(folder, "success_sfx");
            }
            catch
            {
                // no sound is better than a crash
            }
        }

        private static string? Find(string folder, string name)
        {
            foreach (string ext in new[] { ".wav", ".mp3" })
            {
                string file = Path.Combine(folder, name + ext);
                if (File.Exists(file)) return file;
            }
            return null;
        }

        public void PlayError() { if (errorFile != null) Play(errorFile); }
        public void PlaySuccess() { if (successFile != null) Play(successFile); }

        private void Play(string file)
        {
            float volume = Loudness.FromSlider(AppSettings.Sfx / 100f);   // slider 0-100 -> loudness
            player.Play(file, volume);
        }

        public void Dispose() => player.Dispose();
    }
}