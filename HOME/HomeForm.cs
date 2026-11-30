using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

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

        public HomeForm()
        {
            // ---- Landscape window setup ----
            Text = "WaifuTron - Home";
            ClientSize = new Size(1280, 720);
            MinimumSize = new Size(960, 540);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.Black;   // black behind the scene so there is no white flash at startup

            // ---- The scene: bars + character + menu text ----
            // Put your image in the RESOURCES folder and set its
            // "Copy to Output Directory" property to "Copy if newer".
            string characterPath = Path.Combine(AppContext.BaseDirectory, "RESOURCES", CharacterFile);
            // Faint full-window background pictures go in RESOURCES\BACKGROUNDS
            string backgroundsPath = Path.Combine(AppContext.BaseDirectory, "RESOURCES", "BACKGROUNDS");
            var scene = new HomeScene(characterPath, backgroundsPath) { Dock = DockStyle.Fill };

            // ---- Menu buttons (they sit on the bars, top to bottom) ----
            scene.AddItem("Start", StartAction);
            scene.AddItem("Menu", MenuAction);
            scene.AddItem("Exit", Close);

            Controls.Add(scene);

            // ---- Parallax (see Parallax.cs) ----
            parallax = new ParallaxController(this);
            parallax.AddLayer(o => scene.Parallax = o, 1f);
            parallax.Start();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            parallax?.Dispose();
            base.OnFormClosed(e);
        }

        private void StartAction()
        {
            // TODO: start the game / open next form
            MessageBox.Show("Start clicked!");
        }

        private void MenuAction()
        {
            // TODO: open your MENU form, e.g.
            // new WaifuTron.MENU.MenuForm().Show();
            // Hide();
            MessageBox.Show("Menu clicked!");
        }
    }
}