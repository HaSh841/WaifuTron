using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WaifuTron.MENU;
using WaifuTron.SIMPLETRON;

namespace WaifuTron.HOME
{
    // Landscape-oriented home screen (16:9), white background.
    // HomeScene.cs paints the bars, character and menu text.
    // Parallax.cs drives the smooth mouse-parallax effect.
    public class HomeForm : Form
    {
        // Name of your character image inside the RESOURCES folder
        private const string CharacterFile = "wife2.png";

        private ParallaxController? parallax;
        private HomeScene? scene;          // the home screen
        private MenuScene? menu;           // the Menu-Settings page (see the MENU folder)
        private SimpletronScene? simpletron;   // the Simpletron page (see the SIMPLETRON folder)
        private PointF lastParallax;       // mouse parallax before the Parallax setting is applied

        public HomeForm()
        {
            // ---- Landscape window setup ----
            Text = "WaifuTron - Home";
            ClientSize = new Size(1280, 720);
            MinimumSize = new Size(960, 540);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.Black;   // black behind the scene so there is no white flash at startup
            this.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            // ---- The scene: bars + character + menu text ----
            // Put your image in the RESOURCES folder and set its
            // "Copy to Output Directory" property to "Copy if newer".
            string characterPath = Path.Combine(AppContext.BaseDirectory, "RESOURCES", CharacterFile);
            // Faint full-window background pictures go in RESOURCES\BACKGROUNDS
            string backgroundsPath = Path.Combine(AppContext.BaseDirectory, "RESOURCES", "BACKGROUNDS");
            scene = new HomeScene(characterPath, backgroundsPath) { Dock = DockStyle.Fill };

            // ---- Menu buttons (they sit on the bars, top to bottom) ----
            scene.AddItem("Start", StartAction);
            scene.AddItem("Menu", MenuAction);
            scene.AddItem("Exit", Close);

            Controls.Add(scene);

            // ---- Menu-Settings page (lives in the MENU folder, same window, starts hidden) ----
            menu = new MenuScene(scene, homeRowCount: 3) { Dock = DockStyle.Fill, Visible = false };
            Controls.Add(menu);

            // ---- Simpletron page (SIMPLETRON folder, same window, starts hidden) ----
            string girl2Path = Path.Combine(AppContext.BaseDirectory, "RESOURCES", "wife8.png");
            simpletron = new SimpletronScene(scene, homeRowCount: 3, girl2Path) { Dock = DockStyle.Fill, Visible = false };
            Controls.Add(simpletron);

            KeyPreview = true;                                  // so Esc can go back from the menu

            AppSettings.Changed += ApplySettings;
            ApplySettings();

            // ---- Parallax (see Parallax.cs) ----
            parallax = new ParallaxController(this);
            parallax.AddLayer(o => { lastParallax = o; ApplyParallax(); }, 1f);
            parallax.Start();
        }

        // Passes the three Menu-Settings values on to the scene (called at start and on every change)
        private void ApplySettings()
        {
            scene?.SetBgmLevel(AppSettings.Bgm / 100f);
            scene?.SetSfxLevel(AppSettings.Sfx / 100f);
            ApplyParallax();
        }

        // Parallax setting 0-100: 100 = full effect, 0 = everything stays still
        private void ApplyParallax()
        {
            float k = AppSettings.Parallax / 100f;
            var p = new PointF(lastParallax.X * k, lastParallax.Y * k);
            if (scene != null) scene.Parallax = p;
            if (menu != null) menu.Parallax = p;
            if (simpletron != null) simpletron.Parallax = p;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { menu?.GoBack(); simpletron?.GoBack(); }
            base.OnKeyDown(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            AppSettings.Changed -= ApplySettings;
            parallax?.Dispose();
            base.OnFormClosed(e);
        }

        private void StartAction()
        {
            // Plays the sample animation and opens the Simpletron page (SIMPLETRON\SimpletronScene.cs)
            simpletron?.Open();
        }

        private void MenuAction()
        {
            // Plays the sample animation and shows the Menu-Settings page (MENU\MenuScene.cs)
            menu?.Open();
        }
    }
}