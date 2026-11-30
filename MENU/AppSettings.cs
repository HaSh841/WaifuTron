using System;

namespace WaifuTron.MENU
{
    // The three values of the MENU page (each 0 - 100). 100 = how the game behaved before the menu existed.
    //
    //   Parallax : how strongly everything drifts with the mouse (0 = completely still)
    //   Bgm      : background-music volume (100 = the BgmVolume set in HomeScene.cs)
    //   Sfx      : click-sound volume
    //
    // Anything can read them (e.g. a future SIMPLETRON screen). Changing one raises Changed,
    // and HomeForm listens to it and passes the new values on to the scene.
    internal static class AppSettings
    {
        private static int parallax = 100;
        private static int bgm = 100;
        private static int sfx = 100;

        public static event Action? Changed;

        public static int Parallax { get => parallax; set => Update(ref parallax, value); }
        public static int Bgm { get => bgm; set => Update(ref bgm, value); }
        public static int Sfx { get => sfx; set => Update(ref sfx, value); }

        private static void Update(ref int field, int value)
        {
            value = Math.Max(0, Math.Min(100, value));
            if (field == value) return;
            field = value;
            Changed?.Invoke();
        }
    }
}