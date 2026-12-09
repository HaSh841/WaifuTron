// ============================================================
//  WaifuTron
//  Bere, John Benedict S.
//  Diamante, John Mark Y.
// ============================================================
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WaifuTron.HOME
{
    // The whole home screen painted on one surface, back to front:
    //   1. white background with a faint full-window picture that changes every few seconds
    //   2. pink bars (colour taken from the character's hair)
    //   3. the character, drawn in front of the bars, fading in from the left (feather)
    //      so the bars appear to fade out as they go behind her
    //   4. the menu text sitting on the bars, and the "WaifuTron" title top-left
    //      (menu and title use the same script font), with the credits (names) under the title
    // Everything reacts to the mouse through ParallaxController (see Parallax.cs).
    //
    // Performance: the character's feather is baked into her picture once, the text outlines
    // and hover glow are cached, and only the parts of the window that move get repainted.
    internal sealed class HomeScene : Control
    {
        // ================== SETTINGS YOU CAN TWEAK ==================

        // ---- Character ----
        internal const int CharacterWidth = 400;          // width of the character area on the right
        internal const float VisibleHeightFraction = 0.55f; // 0.55 = about head to waist
        internal const float OffsetX = 0.06f;             // nudge the crop left/right
        internal const float OffsetY = 0f;                // nudge the crop up/down
        internal const float FeatherWidth = 160f;         // soft fade on the character's left edge
        internal const float CharacterParallax = 0.05f;   // how far she slides (fraction of her size)

        // ---- Bars ----
        // Leave as Color.Empty to take the colour from the character's hair automatically.
        // Or set your own, e.g. Color.FromArgb(244, 166, 178)
        internal static readonly Color ManualBarColor = Color.Empty;
        internal static readonly Color FallbackBarColor = Color.FromArgb(244, 168, 180);
        internal const int BarOpacity = 235;              // 0-255
        internal const int BarHeight = 32;
        internal const int BarGap = 14;                   // space between bars
        // Vertical position of the bar stack: 0.5 = middle of the window, bigger = lower.
        internal const float BarsVerticalCenter = 0.74f;
        // Where each bar starts, as a fraction of the window width (staggered like your mockup)
        internal static readonly float[] BarStart = { 0.15f, 0.23f, 0.30f };
        // Where each bar ends, in pixels past the left edge of the character area.
        // The bars run BEHIND the character, so the character's own feather hides/fades them.
        // (Bars that end past the right edge of the window just run off the screen.)
        internal static readonly float[] BarEnd = { 300f, 460f, 520f };
        internal const float TextPadding = 28f;           // gap between bar start and its text

        // ---- Parallax (pixels at the window edge) ----
        internal static readonly float[] BarParallaxX = { 10f, 14f, 18f };  // each bar moves a bit differently
        internal const float BarParallaxY = 5f;
        internal const float TextExtraParallax = 4f;      // text drifts slightly more than its bar

        // ---- Font (used by BOTH the title and the menu text) ----
        // Change this to the exact name of the font you want.
        // The font is looked for in this order:
        //   1. font files (.ttf / .otf) in RESOURCES\FONTS  (travels with your app)
        //   2. fonts installed in Windows
        //   3. the next one in FallbackFonts
        internal const string FontName = "Romance Delighter";
        internal static readonly string[] FallbackFonts =
            { "Edwardian Script ITC", "Palace Script MT", "Monotype Corsiva", "Times New Roman" };

        // ---- Menu text ----
        // (script fonts have small letters, so the sizes are bigger than a normal font)
        internal const float BaseSize = 20f;
        internal const float PopSize = 28f;
        internal const int PopSteps = 8;
        internal const float MenuTextOffsetY = 0f;        // nudge the menu text up (-) or down (+)

        // ---- Title ----
        internal const string TitleText = "WaifuTron";
        internal const float TitleSize = 64f;             // points
        internal const float TitleLeft = 0.03f;           // position, as a fraction of the window
        internal const float TitleTop = 0.05f;
        internal const float TitleParallaxX = 16f;        // pixels it drifts at the window edge
        internal const float TitleParallaxY = 10f;

        // ---- Credits (shown under the title) ----
        internal static readonly string[] CreditLines =
            { "Bere, John Benedict S.", "Diamante, John Mark Y." };
        internal const string CreditFontName = "Segoe UI"; // font of the names (not the script font)
        internal const float CreditSize = 14f;            // points
        internal const float CreditGap = 12f;             // space between the title and the first name
        internal const float CreditLineGap = 4f;          // space between the two names

        // ---- Background pictures ----
        // Pictures are taken from RESOURCES\BACKGROUNDS (png / jpg / bmp / gif). One fills the
        // whole window, faintly, and a new one fades in every few seconds.
        internal const float BackgroundOpacity = 0.18f;   // 0-1, lower = fainter (menu/character clearer)
        internal const int BackgroundIntervalMs = 3000;   // a new picture every 3 seconds
        internal const int BackgroundFadeMs = 900;        // how long the cross-fade takes

        // ---- Startup fade-in (starts black, then the screen fades in) ----
        internal const int IntroHoldMs = 300;             // stays fully black for this long
        internal const int IntroFadeMs = 1800;            // then fades in over this long

        // ---- Bar slide-in (bars come out from behind the character, then stop in place) ----
        internal const int BarIntroDelayMs = 1400;        // wait this long after start before the first bar moves
        internal const int BarIntroMs = 800;              // how long each bar takes to slide out
        internal const int BarIntroStaggerMs = 180;       // delay between one bar and the next

        // ---- Bar slide-out on exit (bars go back behind the character, then the screen fades) ----
        internal const int BarOutroMs = 600;              // how long each bar takes to slide away
        internal const int BarOutroStaggerMs = 120;       // delay between one bar and the next (last bar goes first)
        internal static int BarOutroTotalMs => BarOutroMs + 2 * BarOutroStaggerMs;
        private readonly float[] outroStartReveal = { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };

        // ---- Music ----
        // Background music from RESOURCES\BGM. It fades in together with the screen.
        // 0-1: how loud the music gets at its loudest (the click sound is always full volume,
        // so keep this lower than 1 to keep the music quieter than the click).
        internal const float BgmVolume = 0.30f;

        // ---- Exit fade-out (screen fades to black, music fades to silence, sound finishes) ----
        internal const int OutroFadeMs = 1500;            // how long the fade to black takes
        internal const int OutroMaxWaitMs = 3000;         // longest wait at black for the click sound to end

        // =============================================================

        internal const int GlowMargin = 14;

        private sealed class Item
        {
            public string Text = "";
            public Action? Callback;
            public float FontSize = BaseSize;

            // cached drawing data (rebuilt only when the font size or DPI changes)
            public GraphicsPath? Path;
            public RectangleF PathBounds;
            public Bitmap? Glow;
            public float BuiltSize = -1f;
            public int BuiltDpi = -1;

            public void Reset()
            {
                Path?.Dispose(); Path = null;
                Glow?.Dispose(); Glow = null;
                BuiltSize = -1f;
            }
        }

        private readonly List<Item> items = new List<Item>();
        private readonly FontFamily fontFamily = LoadFont(FontName, FallbackFonts);

        // title outline (built once, redrawn at a drifting position)
        private GraphicsPath? titlePath;
        private RectangleF titleBounds;
        private int titleDpi = -1;

        // credits (names under the title), built together with the title
        private GraphicsPath[]? creditPaths;
        private RectangleF[]? creditBounds;

        private readonly Image? image;
        private readonly Color barColor;
        private readonly ImageAttributes wrap = new ImageAttributes();
        private Bitmap? cache;

        private readonly System.Windows.Forms.Timer popTimer =
            new System.Windows.Forms.Timer { Interval = 12 };
        private int popIndex = -1;
        private int popStep;
        private bool popGrowing;

        private int hoverIndex = -1;
        private PointF parallax;

        // ---- background pictures ----
        private sealed class BackgroundPic
        {
            public Bitmap Bmp = null!;
            public long Born;
            public long Died = -1;     // -1 = still showing
        }

        private readonly List<BackgroundPic> backgrounds = new List<BackgroundPic>();
        private readonly string[] backgroundFiles;
        private readonly ClickSound clickSound;
        private readonly BgmPlayer bgm;
        private int backgroundIndex;
        private bool generating;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly System.Windows.Forms.Timer bgTimer =
            new System.Windows.Forms.Timer { Interval = 400 };   // first one shows quickly
        private readonly System.Windows.Forms.Timer fadeTimer =
            new System.Windows.Forms.Timer { Interval = 30 };
        private readonly ImageAttributes bgAttr = new ImageAttributes();

        // ---- startup fade-in ----
        private readonly System.Windows.Forms.Timer introTimer =
            new System.Windows.Forms.Timer { Interval = 15 };
        private long introStart;
        private bool introDone;

        // ---- exit fade-out ----
        private readonly System.Windows.Forms.Timer outroTimer =
            new System.Windows.Forms.Timer { Interval = 15 };
        private long outroStart;
        private bool outroActive;
        private bool outroDone;
        private Form? hostForm;
        private readonly ColorMatrix bgMatrix = new ColorMatrix();

        // -1..1 on each axis, set by the ParallaxController
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PointF Parallax
        {
            get => parallax;
            set
            {
                if (value == parallax) return;
                parallax = value;
                UpdateHover(PointToClient(Cursor.Position));   // keep hover correct while things drift
                InvalidateAnimated();
            }
        }

        // The folders are optional: if left out, RESOURCES\BACKGROUNDS, RESOURCES\CLICK_SFX
        // and RESOURCES\BGM are used
        public HomeScene(string characterPath, string? backgroundFolder = null,
                         string? clickSfxFolder = null, string? bgmFolder = null)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            DoubleBuffered = true;
            BackColor = Color.White;
            TabStop = false;

            wrap.SetWrapMode(WrapMode.TileFlipXY);          // avoids thin edge lines when panning

            if (File.Exists(characterPath))
            {
                // copy into memory so the file isn't locked while the app runs
                using var temp = Image.FromFile(characterPath);
                image = new Bitmap(temp);
            }

            barColor = !ManualBarColor.IsEmpty ? ManualBarColor
                     : image != null ? SampleHairColor(image)
                     : FallbackBarColor;

            popTimer.Tick += PopTimer_Tick;

            backgroundFiles = FindBackgrounds(backgroundFolder ??
                System.IO.Path.Combine(AppContext.BaseDirectory, "RESOURCES", "BACKGROUNDS"));
            clickSound = new ClickSound(clickSfxFolder ??
                System.IO.Path.Combine(AppContext.BaseDirectory, "RESOURCES", "CLICK_SFX"));
            bgm = new BgmPlayer(bgmFolder ??
                System.IO.Path.Combine(AppContext.BaseDirectory, "RESOURCES", "BGM"), BgmVolume);

            bgTimer.Tick += BgTimer_Tick;
            introTimer.Tick += IntroTimer_Tick;
            outroTimer.Tick += OutroTimer_Tick;
            fadeTimer.Tick += FadeTimer_Tick;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            bgTimer.Start();

            introStart = clock.ElapsedMilliseconds;   // start the black -> screen fade
            for (int k = 0; k < BarReveal.Length; k++) BarReveal[k] = 0f;   // bars start hidden behind the character
            introTimer.Start();
            bgm.Start();                              // music starts silent, fades in with the screen

            // when the window is asked to close, fade out first instead of closing straight away
            hostForm = FindForm();
            if (hostForm != null) hostForm.FormClosing += HostForm_FormClosing;
        }

        public void AddItem(string text, Action callback)
        {
            items.Add(new Item { Text = text, Callback = callback });
            Invalidate();
        }

        // Only repaint the parts of the window that can actually move
        // (the character area and the horizontal band the bars live in).
        private void InvalidateAnimated()
        {
            if (Width <= 0 || Height <= 0) return;

            Invalidate(new Rectangle(Width - PanelWidth, 0, PanelWidth, Height));

            EnsureTitle();
            if (titlePath != null)
            {
                // taller than the title alone, so the names under it are repainted too
                Invalidate(new Rectangle(
                    (int)(Width * TitleLeft) - 40, (int)(Height * TitleTop) - 40,
                    (int)titleBounds.Width + 80, (int)titleBounds.Height + 160));
            }

            if (items.Count > 0)
            {
                int top = Math.Max(0, (int)BarTop(0) - 24);
                int bottom = Math.Min(Height, (int)(BarTop(items.Count - 1) + BarHeight) + 24);
                if (bottom > top) Invalidate(new Rectangle(0, top, Width, bottom - top));
            }
        }

        // ------------------------------------------------------------------
        // Full-window background pictures
        // ------------------------------------------------------------------
        private static string[] FindBackgrounds(string folder)
        {
            var list = new List<string>();
            try
            {
                if (Directory.Exists(folder))
                {
                    foreach (string f in Directory.GetFiles(folder))
                    {
                        string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                        if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif")
                            list.Add(f);
                    }
                }
            }
            catch { /* unreadable folder: just no background */ }

            // shuffle so the order is different every run
            var rng = new Random();
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list.ToArray();
        }

        private string? NextBackgroundFile()
        {
            if (backgroundFiles.Length == 0) return null;
            string f = backgroundFiles[backgroundIndex % backgroundFiles.Length];
            backgroundIndex++;
            return f;
        }

        private void BgTimer_Tick(object? sender, EventArgs e)
        {
            // nothing to show, or only one picture and it is already up: stop checking
            if (backgroundFiles.Length == 0 ||
                (backgroundFiles.Length == 1 && backgrounds.Count > 0))
            {
                bgTimer.Stop();
                return;
            }
            if (Width < 300 || Height < 200) return;   // window not laid out yet

            bgTimer.Interval = BackgroundIntervalMs;
            SpawnBackground();
        }

        // Prepares the next picture on a background thread (so the animation never hitches),
        // then fades it in while the previous one fades out.
        private async void SpawnBackground()
        {
            if (generating || IsDisposed) return;
            string? file = NextBackgroundFile();
            if (file == null) return;

            generating = true;
            try
            {
                int w = Width, h = Height;
                Bitmap bmp = await Task.Run(() => BuildBackground(w, h, file));

                if (IsDisposed) { bmp.Dispose(); return; }

                long now = clock.ElapsedMilliseconds;
                foreach (var old in backgrounds)
                    if (old.Died < 0) old.Died = now;       // previous one starts fading out

                backgrounds.Add(new BackgroundPic { Bmp = bmp, Born = now });
                fadeTimer.Start();
            }
            catch
            {
                // a broken picture file shouldn't crash the app: skip it, try the next one
            }
            finally
            {
                generating = false;
            }
        }

        // Scales the picture to cover the whole window and makes it faint. Runs on a worker thread.
        private static Bitmap BuildBackground(int w, int h, string file)
        {
            using var src = Image.FromFile(file);
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            try
            {
                using var g = Graphics.FromImage(bmp);
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                // "cover": fill the window, crop whatever sticks out (centred)
                float scale = Math.Max((float)w / src.Width, (float)h / src.Height);
                float sw = w / scale, sh = h / scale;
                float sx = (src.Width - sw) / 2f, sy = (src.Height - sh) / 2f;

                using var attr = new ImageAttributes();
                attr.SetColorMatrix(new ColorMatrix { Matrix33 = BackgroundOpacity });
                g.DrawImage(src, new Rectangle(0, 0, w, h), sx, sy, sw, sh, GraphicsUnit.Pixel, attr);
                return bmp;
            }
            catch
            {
                bmp.Dispose();
                throw;
            }
        }

        private float BackgroundAlpha(BackgroundPic b, long now)
        {
            float a = Smooth((now - b.Born) / (float)BackgroundFadeMs);
            if (b.Died >= 0) a *= 1f - Smooth((now - b.Died) / (float)BackgroundFadeMs);
            return a;
        }

        private void FadeTimer_Tick(object? sender, EventArgs e)
        {
            long now = clock.ElapsedMilliseconds;
            Invalidate();

            for (int i = backgrounds.Count - 1; i >= 0; i--)
            {
                BackgroundPic b = backgrounds[i];
                if (b.Died >= 0 && now - b.Died >= BackgroundFadeMs)
                {
                    b.Bmp.Dispose();
                    backgrounds.RemoveAt(i);
                }
            }

            bool busy = false;
            foreach (var b in backgrounds)
                if (b.Died >= 0 || now - b.Born < BackgroundFadeMs) busy = true;
            if (!busy) fadeTimer.Stop();
        }

        private void DrawBackgrounds(Graphics g)
        {
            if (backgrounds.Count == 0) return;

            long now = clock.ElapsedMilliseconds;
            g.InterpolationMode = InterpolationMode.Bilinear;
            Rectangle dest = ClientRectangle;

            foreach (var b in backgrounds)
            {
                float alpha = BackgroundAlpha(b, now);
                if (alpha < 0.01f) continue;

                if (alpha >= 0.995f)
                {
                    g.DrawImage(b.Bmp, dest);
                }
                else
                {
                    bgMatrix.Matrix33 = alpha;
                    bgAttr.SetColorMatrix(bgMatrix);
                    g.DrawImage(b.Bmp, dest, 0, 0, b.Bmp.Width, b.Bmp.Height,
                        GraphicsUnit.Pixel, bgAttr);
                }
            }
        }

        // ------------------------------------------------------------------
        // Hair colour: average of the pink/red pixels in the top of the picture
        // ------------------------------------------------------------------
        private static Color SampleHairColor(Image img)
        {
            const int N = 96;
            using var small = new Bitmap(N, N, PixelFormat.Format32bppArgb);
            using (var sg = Graphics.FromImage(small))
            {
                sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                // only the top part (head + hair)
                var src = new RectangleF(0, 0, img.Width, img.Height * VisibleHeightFraction);
                sg.DrawImage(img, new RectangleF(0, 0, N, N), src, GraphicsUnit.Pixel);
            }

            long r = 0, g = 0, b = 0;
            int count = 0;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    Color c = small.GetPixel(x, y);
                    if (c.A < 200) continue;
                    // "pinkish": red clearly above green and blue, and not too dark
                    if (c.R > 170 && c.R - c.G > 30 && c.R - c.B > 10)
                    {
                        r += c.R; g += c.G; b += c.B;
                        count++;
                    }
                }
            }
            if (count < 30) return FallbackBarColor;
            return Color.FromArgb((int)(r / count), (int)(g / count), (int)(b / count));
        }

        // ------------------------------------------------------------------
        // Geometry
        // ------------------------------------------------------------------
        private static float Param(float[] values, int i) => values[Math.Min(i, values.Length - 1)];
        private static float Clamp1(float v) => Math.Max(-1f, Math.Min(1f, v));
        private static float Smooth(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return t * t * (3f - 2f * t);
        }

        private int PanelWidth => Math.Min(CharacterWidth, Width);
        private float PanelLeft => Width - PanelWidth;

        private float BarTop(int i)
        {
            int n = Math.Max(1, items.Count);
            float total = n * BarHeight + (n - 1) * BarGap;
            float top = Height * BarsVerticalCenter - total / 2f;
            top = Math.Min(top, Height - total - 30f);   // never run off the bottom of the window
            return top + i * (BarHeight + BarGap);
        }

        private float BarLeft(int i) => Width * Param(BarStart, i);

        private PointF BarOffset(int i) =>
            new PointF(parallax.X * Param(BarParallaxX, i), parallax.Y * BarParallaxY);

        // Top-left of the text box (text is vertically centred on its bar)
        private PointF TextOrigin(int i)
        {
            PointF bo = BarOffset(i);
            return new PointF(
                BarLeft(i) + bo.X + TextPadding + parallax.X * TextExtraParallax,
                BarTop(i) + bo.Y + parallax.Y * TextExtraParallax + MenuTextOffsetY);
        }

        // Fonts loaded from RESOURCES\FONTS (kept alive for the whole run of the app)
        private static readonly PrivateFontCollection privateFonts = new PrivateFontCollection();
        private static bool fontFilesLoaded;

        private static void LoadFontFiles()
        {
            if (fontFilesLoaded) return;
            fontFilesLoaded = true;

            try
            {
                string folder = System.IO.Path.Combine(AppContext.BaseDirectory, "RESOURCES", "FONTS");
                if (!Directory.Exists(folder)) return;

                foreach (string file in Directory.GetFiles(folder))
                {
                    string ext = System.IO.Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".ttf" && ext != ".otf") continue;
                    try { privateFonts.AddFontFile(file); }
                    catch { /* not a usable font file: ignore it */ }
                }
            }
            catch { /* unreadable folder: just use installed fonts */ }
        }

        // Finds the font: shipped font files first, then installed fonts, then the fallbacks
        private static FontFamily LoadFont(string preferred, string[] fallbacks)
        {
            LoadFontFiles();

            var names = new List<string> { preferred };
            names.AddRange(fallbacks);

            // 1. fonts shipped in RESOURCES\FONTS
            foreach (FontFamily f in privateFonts.Families)
            {
                if (string.Equals(f.Name, preferred, StringComparison.OrdinalIgnoreCase))
                    return new FontFamily(f.Name, privateFonts);
            }
            // the file's internal name can differ slightly from the name you typed:
            // if you shipped a font file, use it
            if (privateFonts.Families.Length > 0)
                return new FontFamily(privateFonts.Families[0].Name, privateFonts);

            // 2. + 3. installed fonts: preferred, then fallbacks
            FontFamily[] installed = FontFamily.Families;
            foreach (string name in names)
            {
                foreach (FontFamily f in installed)
                {
                    if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase))
                        return new FontFamily(f.Name);
                }
            }
            return new FontFamily(GenericFontFamilies.Serif);
        }

        // Picks a style the font really has (some fonts have no "Regular", which would crash drawing)
        private static FontStyle PickStyle(FontFamily f)
        {
            FontStyle[] order = { FontStyle.Regular, FontStyle.Bold, FontStyle.Italic,
                                  FontStyle.Bold | FontStyle.Italic };
            foreach (FontStyle st in order)
                if (f.IsStyleAvailable(st)) return st;
            return FontStyle.Regular;
        }

        // Turns text into an outline. If the chosen font can't draw it (missing style, no glyphs,
        // broken font file) it falls back to a normal serif font, so the menu never disappears.
        internal GraphicsPath BuildTextPath(string text, float emSize, RectangleF rect, StringFormat format)
        {
            var path = new GraphicsPath();
            try
            {
                path.AddString(text, fontFamily, (int)PickStyle(fontFamily), emSize, rect, format);
            }
            catch
            {
                path.Reset();
            }

            if (path.PointCount == 0)
            {
                path.Reset();
                using var safe = new FontFamily(GenericFontFamilies.Serif);
                path.AddString(text, safe, (int)FontStyle.Regular, emSize, rect, format);
            }
            return path;
        }

        // Credit names use a plain UI font (Segoe UI), not the script font.
        // If Segoe UI isn't installed it falls back to a generic sans-serif font.
        private static GraphicsPath BuildCreditPath(string text, float emSize, RectangleF rect, StringFormat format)
        {
            var path = new GraphicsPath();
            FontFamily family;
            bool owns = true;
            try { family = new FontFamily(CreditFontName); }
            catch { family = new FontFamily(GenericFontFamilies.SansSerif); }

            try
            {
                FontStyle style = family.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
                path.AddString(text, family, (int)style, emSize, rect, format);
            }
            finally
            {
                if (owns) family.Dispose();
            }
            return path;
        }

        // Builds (once) the outline of the title and of the credit names under it
        private void EnsureTitle()
        {
            int dpi = DeviceDpi;
            if (titlePath != null && titleDpi == dpi) return;

            titlePath?.Dispose();
            float emSize = TitleSize * dpi / 72f;
            using var format = new StringFormat(StringFormat.GenericTypographic);
            GraphicsPath path = BuildTextPath(TitleText, emSize, new RectangleF(0, 0, 4000f, 1000f), format);

            titlePath = path;
            titleBounds = path.GetBounds();
            titleDpi = dpi;

            // credits (names), built at the same time
            if (creditPaths != null) foreach (var p in creditPaths) p.Dispose();
            float creditEm = CreditSize * dpi / 72f;
            creditPaths = new GraphicsPath[CreditLines.Length];
            creditBounds = new RectangleF[CreditLines.Length];
            for (int i = 0; i < CreditLines.Length; i++)
            {
                GraphicsPath cp = BuildCreditPath(CreditLines[i], creditEm, new RectangleF(0, 0, 4000f, 1000f), format);
                RectangleF cb = cp.GetBounds();
                using (var m = new Matrix())
                {
                    m.Translate(-cb.X, -cb.Y);          // ink's top-left corner at (0,0)
                    cp.Transform(m);
                }
                creditPaths[i] = cp;
                creditBounds[i] = cp.GetBounds();
            }
        }

        private void DrawTitle(Graphics g)
        {
            if (TitleAlpha <= 0.001f) return;                    // MENU HOOK
            EnsureTitle();
            if (titlePath == null) return;

            // place the visible ink's top-left corner at (TitleLeft, TitleTop), plus the parallax drift
            float inkLeft = Width * TitleLeft + parallax.X * TitleParallaxX;
            float inkTop = Height * TitleTop + parallax.Y * TitleParallaxY;
            int alpha = (int)Math.Round(255f * Math.Min(1f, TitleAlpha));

            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using var brush = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0));   // MENU HOOK

            // title
            g.TranslateTransform(inkLeft - titleBounds.X, inkTop - titleBounds.Y);
            g.FillPath(brush, titlePath);
            g.Restore(state);

            // names, stacked under the title (they fade and drift together with it)
            if (creditPaths == null || creditBounds == null) return;
            float cy = inkTop + titleBounds.Height + CreditGap;
            for (int i = 0; i < creditPaths.Length; i++)
            {
                var st = g.Save();
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TranslateTransform(inkLeft, cy);
                g.FillPath(brush, creditPaths[i]);
                g.Restore(st);
                cy += creditBounds[i].Height + CreditLineGap;
            }
        }

        // Builds (once) the outline of the text at the current size.
        // The text is laid out in a big, tall box (so a tall script font can never be "too big
        // to fit" and vanish), then moved so it sits in the middle of its bar.
        private void EnsureItem(Item item)
        {
            int dpi = DeviceDpi;
            if (item.Path != null && item.BuiltSize == item.FontSize && item.BuiltDpi == dpi) return;

            item.Reset();
            float emSize = item.FontSize * dpi / 72f;
            var layout = new RectangleF(0, 0, 4000f, 1000f);
            using var format = new StringFormat(StringFormat.GenericTypographic);

            // Reference text: the height of a capital sitting on the baseline. Every item is
            // centred using this, so all the menu words line up at the same height.
            float refCenterY;
            using (GraphicsPath refPath = BuildTextPath("Mx", emSize, layout, format))
            {
                RectangleF rb = refPath.GetBounds();
                refCenterY = rb.Top + rb.Height / 2f;
            }

            GraphicsPath path = BuildTextPath(item.Text, emSize, layout, format);
            RectangleF b = path.GetBounds();
            using (var m = new Matrix())
            {
                m.Translate(-b.X, BarHeight / 2f - refCenterY);   // ink starts at x=0, centred on the bar
                path.Transform(m);
            }

            item.Path = path;
            item.PathBounds = path.GetBounds();
            item.BuiltSize = item.FontSize;
            item.BuiltDpi = dpi;
        }

        // Builds (once) a small picture of the soft black glow around the text
        private void EnsureGlow(Item item)
        {
            EnsureItem(item);
            if (item.Glow != null || item.Path == null) return;

            RectangleF b = item.PathBounds;
            int w = (int)Math.Ceiling(b.Width) + 2 * GlowMargin;
            int h = (int)Math.Ceiling(b.Height) + 2 * GlowMargin;

            var bmp = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
            using (var gg = Graphics.FromImage(bmp))
            {
                gg.SmoothingMode = SmoothingMode.AntiAlias;
                gg.TranslateTransform(GlowMargin - b.X, GlowMargin - b.Y);
                // stacked, soft, wide strokes around the letters (widest first)
                for (int k = 6; k >= 1; k--)
                {
                    using var pen = new Pen(Color.FromArgb(38, 0, 0, 0), k * 2)
                    {
                        LineJoin = LineJoin.Round
                    };
                    gg.DrawPath(pen, item.Path);
                }
            }
            item.Glow = bmp;
        }

        // The area the pink bar currently covers (same maths as DrawBar, so it follows
        // the parallax drift and the slide-in animation).
        private RectangleF GetBarRect(int i)
        {
            float reveal = RevealOf(i);
            if (reveal <= 0.001f) return RectangleF.Empty;
            PointF off = BarOffset(i);
            float top = BarTop(i) + off.Y;
            float x0 = BarLeft(i) + off.X;
            float x1 = PanelLeft + Param(BarEnd, i) + off.X;
            x0 = x1 - (x1 - x0) * reveal;
            if (x1 - x0 < 2f) return RectangleF.Empty;
            return new RectangleF(x0, top, x1 - x0, BarHeight);
        }

        private RectangleF GetTextRect(int i)
        {
            Item item = items[i];
            EnsureItem(item);
            PointF o = TextOrigin(i);
            return new RectangleF(o.X + item.PathBounds.X, o.Y + item.PathBounds.Y,
                                  item.PathBounds.Width, item.PathBounds.Height);
        }

        // ------------------------------------------------------------------
        // Painting
        // ------------------------------------------------------------------
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            DrawBackgrounds(g);
            for (int i = 0; i < items.Count; i++) DrawBar(g, i);
            DrawCharacter(g);
            for (int i = 0; i < items.Count; i++) DrawText(g, i);
            DrawTitle(g);

            // black cover for the startup fade-in (drawn last so it hides everything)
            int cover = CoverAlpha();
            if (cover > 0)
            {
                using var black = new SolidBrush(Color.FromArgb(cover, 0, 0, 0));
                g.FillRectangle(black, ClientRectangle);
            }
        }

        // 255 = fully black ... 0 = fully visible
        private int IntroCoverAlpha()
        {
            if (introDone) return 0;
            long t = clock.ElapsedMilliseconds - introStart - IntroHoldMs;
            float p = t <= 0 ? 0f : t / (float)IntroFadeMs;
            if (p >= 1f) return 0;
            return (int)Math.Round(255f * (1f - Smooth(p)));
        }

        // How black the screen is right now (intro fade-in or exit fade-out)
        private int CoverAlpha()
        {
            if (outroActive)
            {
                // first the bars slide away, then everything (girl included) fades to black
                float p = (clock.ElapsedMilliseconds - outroStart - BarOutroTotalMs) / (float)OutroFadeMs;
                p = Math.Max(0f, p);
                return (int)Math.Round(255f * Smooth(p));
            }
            return IntroCoverAlpha();
        }

        // ---- exit: fade to black + music down to silence, let the click sound finish, then close ----
        private void HostForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (e.CloseReason != CloseReason.UserClosing) return;   // Windows shutting down etc.: don't delay
            if (outroDone) return;                                   // fade finished: let it close

            e.Cancel = true;                                         // not yet - fade out first
            if (!outroActive) StartOutro();
        }

        private void StartOutro()
        {
            outroActive = true;
            outroStart = clock.ElapsedMilliseconds;

            introDone = true;
            introTimer.Stop();
            for (int k = 0; k < BarReveal.Length; k++) outroStartReveal[k] = BarReveal[k];
            bgTimer.Stop();                   // no new background pictures while leaving

            hoverIndex = -1;
            Cursor = Cursors.Default;
            outroTimer.Start();
        }

        private void OutroTimer_Tick(object? sender, EventArgs e)
        {
            long now = clock.ElapsedMilliseconds;

            // bars slide back behind the character, last bar first; their text fades with them
            long since = now - outroStart;
            int n = Math.Max(1, items.Count);
            for (int k = 0; k < BarReveal.Length; k++)
            {
                int order = k < n ? (n - 1 - k) : 0;
                float bp = (since - order * BarOutroStaggerMs) / (float)BarOutroMs;
                bp = Math.Max(0f, Math.Min(1f, bp));
                BarReveal[k] = outroStartReveal[k] * (1f - Smooth(bp));
            }

            float p = (since - BarOutroTotalMs) / (float)OutroFadeMs;
            p = Math.Max(0f, p);

            bgm.SetFade(1f - Smooth(p));          // same curve as the screen, so they stay in sync
            Invalidate();

            if (p < 1f) return;

            // fully black and silent now: give the click sound time to finish (but not forever)
            long waited = since - BarOutroTotalMs - OutroFadeMs;
            if (clickSound.IsPlaying() && waited < OutroMaxWaitMs) return;

            outroTimer.Stop();
            outroDone = true;
            hostForm?.Close();                    // this time the form really closes
        }

        private void IntroTimer_Tick(object? sender, EventArgs e)
        {
            if (outroActive) return;
            Invalidate();

            int cover = IntroCoverAlpha();
            bgm.SetFade(1f - cover / 255f);   // same curve as the screen fade, so they stay in sync

            // bars slide out from behind the character, one after another
            long since = clock.ElapsedMilliseconds - introStart - BarIntroDelayMs;
            bool barsDone = true;
            for (int k = 0; k < BarReveal.Length; k++)
            {
                float p = (since - k * BarIntroStaggerMs) / (float)BarIntroMs;
                p = Math.Max(0f, Math.Min(1f, p));
                BarReveal[k] = Smooth(p);
                if (p < 1f && k < Math.Max(1, items.Count)) barsDone = false;
            }

            if (cover == 0 && barsDone)
            {
                for (int k = 0; k < BarReveal.Length; k++) BarReveal[k] = 1f;
                introDone = true;
                introTimer.Stop();
            }
        }

        // Plain solid bar. It is drawn BEFORE the character, so she covers it where she is
        // opaque and her feathered left edge is what makes the bar fade out.
        private void DrawBar(Graphics g, int i)
        {
            float reveal = RevealOf(i);                          // MENU HOOK
            if (reveal <= 0.001f) return;                        // MENU HOOK
            PointF off = BarOffset(i);
            float top = BarTop(i) + off.Y;
            float x0 = BarLeft(i) + off.X;
            float x1 = PanelLeft + Param(BarEnd, i) + off.X;
            x0 = x1 - (x1 - x0) * reveal;                        // MENU HOOK: slides toward the character
            if (x1 - x0 < 2f) return;

            using var brush = new SolidBrush(Color.FromArgb(BarOpacity, barColor));
            g.FillRectangle(brush, x0, top, x1 - x0, BarHeight);
        }

        private void DrawText(Graphics g, int i)
        {
            Item item = items[i];
            EnsureItem(item);
            if (item.Path == null) return;

            float reveal = RevealOf(i);                          // MENU HOOK
            if (reveal <= 0.001f) return;                        // MENU HOOK
            PointF o = TextOrigin(i);
            o.X += RevealShift(i);                               // MENU HOOK: travels with its bar

            if (i == hoverIndex)
            {
                EnsureGlow(item);
                if (item.Glow != null)
                {
                    g.DrawImage(item.Glow, new RectangleF(
                        o.X + item.PathBounds.X - GlowMargin,
                        o.Y + item.PathBounds.Y - GlowMargin,
                        item.Glow.Width, item.Glow.Height));
                }
            }

            var state = g.Save();
            g.TranslateTransform(o.X, o.Y);
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            if (reveal >= 0.999f) g.FillPath(Brushes.Black, item.Path);
            else
            {
                using var fade = new SolidBrush(Color.FromArgb((int)Math.Round(255f * reveal), 0, 0, 0));   // MENU HOOK
                g.FillPath(fade, item.Path);
            }
            g.Restore(state);
        }

        // Builds the pre-scaled picture, slightly bigger than the character area so there is
        // spare room to slide around without showing an empty edge. Transparent background,
        // and the left-edge feather is baked into it, so each frame is just one fast draw.
        private void EnsureCache()
        {
            int pw = PanelWidth, ph = Height;
            if (image == null || pw <= 0 || ph <= 0) return;

            int cw = (int)Math.Ceiling(pw * (1 + 2 * CharacterParallax));
            int ch = (int)Math.Ceiling(ph * (1 + 2 * CharacterParallax));
            if (cache != null && cache.Width == cw && cache.Height == ch) return;

            cache?.Dispose();

            // Crop the top part of the image so it matches the character area's shape
            float srcH = image.Height * VisibleHeightFraction;
            float srcW = srcH * pw / ph;
            if (srcW > image.Width)           // image too narrow: fit width instead
            {
                srcW = image.Width;
                srcH = srcW * ph / pw;
            }

            float srcX = (image.Width - srcW) / 2f + image.Width * OffsetX;
            float srcY = image.Height * OffsetY;
            srcX = Math.Max(0, Math.Min(srcX, image.Width - srcW));
            srcY = Math.Max(0, Math.Min(srcY, image.Height - srcH));

            cache = new Bitmap(cw, ch, PixelFormat.Format32bppPArgb);
            using (var cg = Graphics.FromImage(cache))
            {
                cg.Clear(Color.Transparent);
                cg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                cg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                cg.DrawImage(image, new Rectangle(0, 0, cw, ch),
                    srcX, srcY, srcW, srcH, GraphicsUnit.Pixel, wrap);
            }

            // The view can slide up to (cw - pw) pixels, so keep the picture fully transparent
            // for that many pixels, then fade in over FeatherWidth.
            int lead = cw - pw;
            int feather = (int)Math.Min(FeatherWidth, pw);
            BakeFeather(cache, lead, feather);
        }

        // Multiplies the left part of the picture by a smooth 0 -> 1 ramp (premultiplied alpha)
        private static void BakeFeather(Bitmap bmp, int lead, int feather)
        {
            int cols = Math.Min(bmp.Width, lead + feather);
            if (cols <= 0 || feather <= 0) return;

            var ramp = new float[cols];
            for (int x = 0; x < cols; x++)
                ramp[x] = x < lead ? 0f : Smooth((x - lead + 0.5f) / feather);

            BitmapData data = bmp.LockBits(new Rectangle(0, 0, cols, bmp.Height),
                ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            try
            {
                var row = new byte[cols * 4];
                for (int y = 0; y < bmp.Height; y++)
                {
                    IntPtr ptr = IntPtr.Add(data.Scan0, y * data.Stride);
                    Marshal.Copy(ptr, row, 0, row.Length);
                    for (int x = 0; x < cols; x++)
                    {
                        float a = ramp[x];
                        if (a >= 1f) continue;
                        int o = x * 4;
                        row[o] = (byte)(row[o] * a);
                        row[o + 1] = (byte)(row[o + 1] * a);
                        row[o + 2] = (byte)(row[o + 2] * a);
                        row[o + 3] = (byte)(row[o + 3] * a);
                    }
                    Marshal.Copy(row, 0, ptr, row.Length);
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        private void DrawCharacter(Graphics g)
        {
            int pw = PanelWidth, ph = Height;
            if (pw <= 0 || ph <= 0) return;

            if (image == null)
            {
                TextRenderer.DrawText(g, "Character image not found.\nPut it in RESOURCES.",
                    Font, new Rectangle(Width - pw, 0, pw, ph), Color.Gray,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            EnsureCache();
            if (cache == null) return;

            int px = Width - pw;
            float padX = pw * CharacterParallax;
            float padY = ph * CharacterParallax;
            // Mouse right -> window moves right -> picture appears to move left.
            float vx = padX * (1 + Clamp1(parallax.X));
            float vy = padY * (1 + Clamp1(parallax.Y));

            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.DrawImage(cache, new Rectangle(px, 0, pw, ph),
                vx, vy, pw, ph, GraphicsUnit.Pixel, wrap);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            cache?.Dispose();
            cache = null;
            base.OnSizeChanged(e);
        }

        // ------------------------------------------------------------------
        // Mouse: hover glow + click "pop"
        // ------------------------------------------------------------------
        private void UpdateHover(Point p)
        {
            if (!introDone || outroActive || InputLocked) return;     // MENU HOOK: menu can't be used while fading in/out or while the MENU page is open
            int found = -1;
            for (int i = 0; i < items.Count; i++)
            {
                // hovering the text OR anywhere on its pink bar counts
                RectangleF r = RectangleF.Inflate(GetTextRect(i), 8, 4);
                if (r.Contains(p) || GetBarRect(i).Contains(p)) { found = i; break; }
            }

            if (found != hoverIndex)
            {
                hoverIndex = found;
                Cursor = found >= 0 ? Cursors.Hand : Cursors.Default;
                InvalidateAnimated();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateHover(e.Location);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverIndex != -1)
            {
                hoverIndex = -1;
                Cursor = Cursors.Default;
                InvalidateAnimated();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (!introDone || outroActive || hoverIndex < 0 || popTimer.Enabled) return;   // only clicks on the text count
            clickSound.Play();
            popIndex = hoverIndex;
            popStep = 0;
            popGrowing = true;
            popTimer.Start();
        }

        private void PopTimer_Tick(object? sender, EventArgs e)
        {
            if (popIndex < 0 || popIndex >= items.Count) { popTimer.Stop(); return; }

            Item item = items[popIndex];
            popStep++;
            float t = (float)popStep / PopSteps;

            if (popGrowing)
            {
                item.FontSize = BaseSize + (PopSize - BaseSize) * t;
                if (popStep >= PopSteps) { popGrowing = false; popStep = 0; }
            }
            else
            {
                item.FontSize = PopSize - (PopSize - BaseSize) * t;
                if (popStep >= PopSteps)
                {
                    popTimer.Stop();
                    item.FontSize = BaseSize;
                    popIndex = -1;
                    InvalidateAnimated();
                    item.Callback?.Invoke();
                    return;
                }
            }
            InvalidateAnimated();
        }

        // ------------------------------------------------------------------
        // MENU HOOKS - used by MENU\MenuScene.cs for the Home <-> Menu page transition.
        // On their own they change nothing: with the defaults below the home screen
        // looks and behaves exactly as before.
        // ------------------------------------------------------------------
        internal float TitleAlpha = 1f;                                              // 1 = visible, 0 = hidden
        internal readonly float[] BarReveal = { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };   // per bar: 1 = out, 0 = hidden behind the character
        internal bool InputLocked { get; private set; }
        internal bool IsBusy => !introDone || outroActive;                           // fading in / fading out
        internal Color BarColor => barColor;
        internal float PanelLeftX => PanelLeft;

        private float RevealOf(int i) => BarReveal[Math.Min(i, BarReveal.Length - 1)];

        // how far (px) the bar's left edge has slid to the right; its text travels with it
        private float RevealShift(int i)
        {
            float reveal = RevealOf(i);
            if (reveal >= 1f) return 0f;
            PointF off = BarOffset(i);
            float x0 = BarLeft(i) + off.X;
            float x1 = PanelLeft + Param(BarEnd, i) + off.X;
            return (x1 - x0) * (1f - reveal);
        }

        internal void LockInput(bool locked)
        {
            InputLocked = locked;
            if (locked && hoverIndex != -1)
            {
                hoverIndex = -1;
                Cursor = Cursors.Default;
                InvalidateAnimated();
            }
        }

        internal void PlayClick() => clickSound.Play();
        internal void SetBgmLevel(float v01) => bgm.SetMaster(v01);      // 0..1
        internal void SetSfxLevel(float v01) => clickSound.SetVolume(v01); // 0..1

        // The three layers the menu page re-uses so it looks identical to the home screen
        internal void PaintBackgroundLayer(Graphics g) { g.Clear(BackColor); DrawBackgrounds(g); }
        internal void PaintCharacterLayer(Graphics g) => DrawCharacter(g);
        internal void PaintCoverLayer(Graphics g)
        {
            int cover = CoverAlpha();
            if (cover <= 0) return;
            using var black = new SolidBrush(Color.FromArgb(cover, 0, 0, 0));
            g.FillRectangle(black, ClientRectangle);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                popTimer.Dispose();
                bgTimer.Dispose();
                introTimer.Dispose();
                outroTimer.Dispose();
                if (hostForm != null) hostForm.FormClosing -= HostForm_FormClosing;
                clickSound.Dispose();
                bgm.Dispose();
                fadeTimer.Dispose();
                bgAttr.Dispose();
                foreach (var b in backgrounds) b.Bmp.Dispose();
                image?.Dispose();
                cache?.Dispose();
                wrap.Dispose();
                titlePath?.Dispose();
                if (creditPaths != null) foreach (var p in creditPaths) p.Dispose();
                fontFamily.Dispose();
                foreach (var item in items) item.Reset();
            }
            base.Dispose(disposing);
        }
    }
}