using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using WaifuTron.MENU;

namespace WaifuTron.SIMPLETRON
{
    // Plays one voice line when a Simpletron program FAILS and another when it RUNS successfully.
    //
    // Put two files in RESOURCES\CLICK_SFX\SIMPLETRON (.wav or .mp3):
    //     error_sfx.wav     -> syntax error / bad input / runtime error (divide by zero, overflow, ...)
    //     success_sfx.wav   -> the program reached HALT (43) normally
    // Uses the built-in Windows media player (winmm), same as HOME\ClickSound.cs.
    // The volume follows the SFx slider of the MENU page.
    internal sealed class ResultSound : IDisposable
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        private static extern int mciSendString(string command, StringBuilder? returnString,
                                                int returnLength, IntPtr callback);

        private const string ErrorAlias = "waifuresulterr";
        private const string SuccessAlias = "waifuresultok";

        private bool hasError, hasSuccess;

        public ResultSound(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                hasError = Open(folder, "error_sfx", ErrorAlias);
                hasSuccess = Open(folder, "success_sfx", SuccessAlias);
            }
            catch
            {
                // no sound is better than a crash
            }
        }

        // opens "<name>.wav" or "<name>.mp3" from the folder once, so playing it later is instant
        private static bool Open(string folder, string name, string alias)
        {
            foreach (string ext in new[] { ".wav", ".mp3" })
            {
                string file = Path.Combine(folder, name + ext);
                if (!File.Exists(file)) continue;

                string type = ext == ".wav" ? "waveaudio" : "mpegvideo";
                if (mciSendString($"open \"{file}\" type {type} alias {alias}", null, 0, IntPtr.Zero) == 0)
                    return true;
            }
            return false;
        }

        public void PlayError() { if (hasError) Play(ErrorAlias); }
        public void PlaySuccess() { if (hasSuccess) Play(SuccessAlias); }

        private static void Play(string alias)
        {
            try
            {
                int volume = (int)Math.Round(10f * Math.Max(0, Math.Min(100, AppSettings.Sfx)));  // 0..1000
                mciSendString($"setaudio {alias} volume to {volume}", null, 0, IntPtr.Zero);
                mciSendString($"play {alias} from 0", null, 0, IntPtr.Zero);   // restarts if already playing
            }
            catch { /* ignore */ }
        }

        public void Dispose()
        {
            try
            {
                if (hasError) mciSendString($"close {ErrorAlias}", null, 0, IntPtr.Zero);
                if (hasSuccess) mciSendString($"close {SuccessAlias}", null, 0, IntPtr.Zero);
            }
            catch { /* ignore */ }
            hasError = hasSuccess = false;
        }
    }
}