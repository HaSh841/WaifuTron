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
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WaifuTron.HOME;

namespace WaifuTron.SIMPLETRON
{
    // The Simpletron page. Same window as the home screen, same idea as MENU\MenuScene.cs:
    //
    //   Open()    plays your sample animation:
    //             home bars slide out -> girl + title fade out -> a thin line drops down into the
    //             gray card while the title and the second girl fade in -> the Back bar slides in
    //   GoBack()  plays exactly the same timeline in reverse and returns to the home screen.
    //
    // Background, bar colour/size, font and title position are taken from HomeScene.
    internal sealed class SimpletronScene : Control
    {
        // ================== SETTINGS YOU CAN TWEAK ==================

        // ---- Card (fractions of the window, measured from your sample video) ----
        private const float CardLeft = 0.3688f;
        private const float CardTop = 0.0833f;
        private const float CardWidth = 0.5789f;
        private const float CardHeight = 0.7014f;
        private const float CardRadiusFraction = 0.019f;     // corner radius, fraction of window width
        // How far the whole card (with everything on it) drifts with the mouse, in pixels at the
        // window edge. Set both to 0 to make the card stand still. (The card moves in whole
        // pixels, so a very small number just means fewer, smaller steps.)
        private const float CardParallaxX = 8f;
        private const float CardParallaxY = 5f;
        private static readonly Color CardColor = Color.FromArgb(233, 233, 233);

        // ---- Inner cards (Program / Memory / Output) ----
        private static readonly Color InnerColor = Color.FromArgb(250, 250, 250);
        private static readonly Color PillColor = Color.FromArgb(238, 238, 238);   // the input box
        private const float ButtonFontScale = 1.3f;          // script font is thin, so it is drawn bigger
        private const float TitleFontScale = 1.5f;           // card titles ("Program", "Memory", "Output")

        // ---- Back bar (right end runs off the screen, like in the video) ----
        private const float BackLeftFraction = 0.644f;       // where its left end stops
        private const float BackCenterYFraction = 0.919f;    // vertical centre

        // ---- Second girl (bottom-left) ----
        private const float GirlHeightFraction = 0.52f;      // her height, fraction of the window height
        private const float GirlMaxWidthFraction = 0.34f;    // she is cut off here on the right
        private const int GirlFeather = 40;                  // soft fade on her cut edge, pixels

        // ---- Transition (seconds, measured from your sample video) ----
        // 0 = the moment the home bars are gone. Everything below is a function of this one clock,
        // so Back simply runs it backwards.
        private const float TransitionSpeed = 1f;            // 1 = same speed as the sample
        private const float BarOutDuration = 0.50f;          // home bars (same as the Menu page)
        private const float BarOutStagger = 0.12f;
        private const float GirlOutDuration = 0.85f;         // first girl fades out
        private const float TitleOutDuration = 0.70f;        // title fades out
        private const float TitleInStart = 0.85f;            // title fades back in
        private const float TitleInDuration = 0.55f;
        private const float GirlInStart = 0.75f;             // second girl fades in
        private const float GirlInDuration = 0.75f;
        private const float CardStart = 0.80f;               // card drops down
        private const float CardDuration = 1.45f;
        private const float BackStart = 1.55f;               // Back bar slides in
        private const float BackDuration = 0.95f;
        private const float Total = BackStart + BackDuration;

        private const string SampleProgram =
            "+1007 ; READ A\r\n+1008 ; READ B\r\n+2007 ; LOAD A\r\n+3008 ; ADD B\r\n" +
            "+2109 ; STORE C\r\n+1109 ; WRITE C\r\n+4300 ; HALT\r\n+0000 ; A\r\n+0000 ; B\r\n+0000 ; C";

        // =============================================================

        private enum Mode { Hidden, ToOpen, Open, ToHome }

        private readonly HomeScene home;
        private readonly int homeRows;
        private readonly float barsOutTotal;

        private Mode mode = Mode.Hidden;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long transStart;
        private readonly System.Windows.Forms.Timer animTimer =
            new System.Windows.Forms.Timer { Interval = 15 };

        // animated state (all set by ApplyAt)
        private float girl1Alpha = 1f;
        private float titleAlpha;
        private float girl2Alpha;
        private float cardReveal;
        private float backReveal;

        private PointF parallax;
        private Point cardShift;                   // the card's current drift, in whole pixels

        // the card (shadow, inner cards, titles) is drawn once into this picture and then just
        // moved, so the mouse parallax doesn't redraw all the soft shadows every frame
        private Bitmap? cardCache;
        private Point cardCacheOrigin, cardCacheShift;
        private bool cardCacheDirty = true;
        private const int CardCacheMargin = 16;    // room around the card for its shadow

        // images
        private readonly Image? girlImage;
        private Bitmap? girlBaked;
        private Bitmap? charBuf;
        private readonly ColorMatrix alphaMatrix = new ColorMatrix();
        private readonly ImageAttributes alphaAttr = new ImageAttributes();

        // title / Back text outlines
        private GraphicsPath? titlePath;
        private RectangleF titleBounds;
        private int titleDpi = -1;

        private float backFontSize = HomeScene.BaseSize;
        private GraphicsPath? backPath;
        private RectangleF backBounds;
        private float backBuiltSize = -1f;
        private int backBuiltDpi = -1;
        private Bitmap? backGlow;
        private bool hoverBack;

        private readonly System.Windows.Forms.Timer popTimer =
            new System.Windows.Forms.Timer { Interval = 12 };
        private int popStep;
        private bool popGrowing;

        // Simpletron
        private readonly SimpletronMachine machine = new SimpletronMachine();
        // error / success voice lines (files in RESOURCES\CLICK_SFX\SIMPLETRON, see ResultSound.cs)
        private readonly ResultSound resultSound = new ResultSound(                                   // <-- NEW
            Path.Combine(AppContext.BaseDirectory, "RESOURCES", "SIMPLETRON_SFX"));          // <-- NEW
        private readonly System.Windows.Forms.Timer runTimer =
            new System.Windows.Forms.Timer { Interval = 15 };
        private bool running;
        private bool promptShown;

        private readonly List<Control> ctrls = new List<Control>();
        private PillButton btnSample = null!, btnLoad = null!, btnRun = null!, btnStep = null!, btnReset = null!;
        private Label lblRegs = null!;
        private HintTextBox txtProgram = null!;     // empty box that only SHOWS the sample as a faint hint
        private TextBox txtConsole = null!, txtInput = null!;
        private MemoryView memView = null!;
        private Font? uiFont, monoFont;
        private int fontPx = -1;

        // inner cards (painted by the scene, under the controls)
        private bool showInner;
        private RectangleF progCard, memCard, outCard, pillRect;
        private float cardPad = 10f;

        // the script font used by the home bars / Back bar, for the buttons and card titles
        private readonly PrivateFontCollection scriptFonts = new PrivateFontCollection();
        private FontFamily? scriptFamily;
        private Font? buttonFont, titleFont;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PointF Parallax
        {
            get => parallax;
            set
            {
                if (value == parallax) return;
                parallax = value;

                // the card only moves when its whole-pixel position really changes, and then
                // everything on it is moved in one go (not one control at a time)
                var target = new Point(
                    (int)Math.Round(parallax.X * CardParallaxX),
                    (int)Math.Round(parallax.Y * CardParallaxY));
                if (target != cardShift)
                {
                    int dx = target.X - cardShift.X, dy = target.Y - cardShift.Y;
                    cardShift = target;
                    if (mode == Mode.Open) ShiftControls(dx, dy);
                }

                if (Visible) Invalidate();
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr BeginDeferWindowPos(int nNumWindows);

        [DllImport("user32.dll")]
        private static extern IntPtr DeferWindowPos(IntPtr hWinPosInfo, IntPtr hWnd, IntPtr hWndInsertAfter,
                                                    int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool EndDeferWindowPos(IntPtr hWinPosInfo);

        private const uint SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

        // Slides the buttons, text boxes and memory grid (and the inner card rectangles that are
        // painted behind them) by the same amount, all at once.
        private void ShiftControls(int dx, int dy)
        {
            progCard.Offset(dx, dy); memCard.Offset(dx, dy);
            outCard.Offset(dx, dy); pillRect.Offset(dx, dy);

            if (!TryMoveTogether(dx, dy))
                foreach (Control c in ctrls) c.Location = new Point(c.Left + dx, c.Top + dy);
        }

        // One batched window move: Windows repaints once instead of once per control
        private bool TryMoveTogether(int dx, int dy)
        {
            try
            {
                IntPtr h = BeginDeferWindowPos(ctrls.Count);
                if (h == IntPtr.Zero) return false;

                foreach (Control c in ctrls)
                {
                    h = DeferWindowPos(h, c.Handle, IntPtr.Zero, c.Left + dx, c.Top + dy, 0, 0,
                                       SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                    if (h == IntPtr.Zero) return false;      // nothing was moved: caller falls back
                }
                return EndDeferWindowPos(h);
            }
            catch
            {
                return false;
            }
        }

        public SimpletronScene(HomeScene home, int homeRowCount, string? secondGirlPath = null)
        {
            this.home = home;
            homeRows = Math.Max(0, Math.Min(homeRowCount, home.BarReveal.Length));
            barsOutTotal = Math.Max(0, homeRows - 1) * BarOutStagger + BarOutDuration;

            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            DoubleBuffered = true;
            BackColor = Color.White;
            TabStop = false;

            // find the second girl: the given path first, then the project's RESOURCES folder
            string? girlFile = null;
            if (secondGirlPath != null)
            {
                if (File.Exists(secondGirlPath)) girlFile = secondGirlPath;
                else girlFile = FindPath(Path.Combine("RESOURCES", Path.GetFileName(secondGirlPath)));
            }
            if (girlFile != null)
            {
                try { using (var tmp = Image.FromFile(girlFile)) girlImage = new Bitmap(tmp); }
                catch { girlImage = null; }
            }

            LoadScriptFont();
            BuildUi();

            machine.Output += s => AppendLine(s);
            machine.Message += s => AppendLine(s);

            animTimer.Tick += AnimTimer_Tick;
            popTimer.Tick += PopTimer_Tick;
            runTimer.Tick += RunTimer_Tick;
        }

        // ------------------------------------------------------------------
        // Resource lookup
        // ------------------------------------------------------------------

        // looks in the exe folder, then up through the parent folders (so it also finds the
        // project's RESOURCES folder when "Copy to Output Directory" was not set)
        private static string? FindPath(string relative)
        {
            string? dir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            for (int up = 0; up < 7 && !string.IsNullOrEmpty(dir); up++)
            {
                string p = Path.Combine(dir, relative);
                if (File.Exists(p) || Directory.Exists(p)) return p;
                dir = Path.GetDirectoryName(dir);
            }
            return null;
        }

        // the same script font the home bars and the Back bar use
        private void LoadScriptFont()
        {
            try
            {
                string? folder = FindPath(Path.Combine("RESOURCES", "FONT"));
                if (folder == null || !Directory.Exists(folder)) return;

                foreach (string file in Directory.GetFiles(folder))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext == ".ttf" || ext == ".otf") scriptFonts.AddFontFile(file);
                }

                foreach (FontFamily f in scriptFonts.Families)
                    if (f.Name.IndexOf(HomeScene.FontName, StringComparison.OrdinalIgnoreCase) >= 0)
                    { scriptFamily = f; return; }

                if (scriptFonts.Families.Length > 0) scriptFamily = scriptFonts.Families[0];
            }
            catch { scriptFamily = null; }
        }

        // ------------------------------------------------------------------
        // Public: open / close the page
        // ------------------------------------------------------------------
        public void Open()
        {
            if (mode != Mode.Hidden) return;
            home.LockInput(true);
            girl1Alpha = 1f; titleAlpha = 0f; girl2Alpha = 0f; cardReveal = 0f; backReveal = 0f;
            hoverBack = false;
            mode = Mode.ToOpen;
            transStart = clock.ElapsedMilliseconds;
            animTimer.Interval = 15;
            animTimer.Start();
        }

        public void GoBack()
        {
            if (!Interactive) return;
            StopRun();
            ShowControls(false);
            ClearHover();
            mode = Mode.ToHome;
            transStart = clock.ElapsedMilliseconds;
            animTimer.Interval = 15;
            animTimer.Start();
        }

        private bool Interactive => mode == Mode.Open && !home.IsBusy && !popTimer.Enabled;

        // ------------------------------------------------------------------
        // Transition (the sample animation)
        // ------------------------------------------------------------------
        private static float Clamp01(float v) => Math.Max(0f, Math.Min(1f, v));

        private static float Smooth(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static float EaseIn(float t)
        {
            t = Clamp01(t);
            return 0.5f * (Smooth(t) + t * t);
        }

        private static float EaseOut(float t)
        {
            t = Clamp01(t);
            return 0.5f * (Smooth(t) + (1f - (1f - t) * (1f - t)));
        }

        // t runs from -barsOutTotal (home screen untouched) to Total (page fully open)
        private void ApplyAt(float t)
        {
            for (int k = 0; k < homeRows; k++)
                home.BarReveal[k] = 1f - EaseIn((t + barsOutTotal - k * BarOutStagger) / BarOutDuration);
            home.TitleAlpha = t < 0f ? 1f : 0f;

            float u = Math.Max(0f, t);
            girl1Alpha = 1f - Smooth(u / GirlOutDuration);
            titleAlpha = u < TitleInStart
                ? 1f - Smooth(u / TitleOutDuration)
                : EaseOut((u - TitleInStart) / TitleInDuration);
            girl2Alpha = EaseOut((u - GirlInStart) / GirlInDuration);
            cardReveal = Smooth((u - CardStart) / CardDuration);
            backReveal = EaseOut((u - BackStart) / BackDuration);
        }

        private void AnimTimer_Tick(object? sender, EventArgs e)
        {
            if (mode == Mode.ToOpen || mode == Mode.ToHome)
            {
                bool forward = mode == Mode.ToOpen;
                float el = (clock.ElapsedMilliseconds - transStart) / 1000f * TransitionSpeed;
                float t = forward ? -barsOutTotal + el : Total - el;
                t = Math.Max(-barsOutTotal, Math.Min(Total, t));
                ApplyAt(t);

                // hand painting over when the home bars are gone / about to come back.
                // Both draw the same background + first girl + title, so nothing visibly changes.
                if (t >= 0f && !Visible) { Visible = true; BringToFront(); }
                else if (t < 0f && Visible) Visible = false;

                if (forward && t >= Total) FinishOpen();
                else if (!forward && t <= -barsOutTotal) FinishClose();
            }
            else if (mode == Mode.Open && home.IsBusy)
            {
                ShowControls(false);   // the window is closing and fading out
            }

            Redraw();
        }

        private void FinishOpen()
        {
            ApplyAt(Total);
            mode = Mode.Open;
            animTimer.Interval = 33;           // idle: just keep the background alive
            LayoutControls();
            RefreshView();
            ShowControls(true);
        }

        private void FinishClose()
        {
            Visible = false;
            for (int k = 0; k < homeRows; k++) home.BarReveal[k] = 1f;
            home.TitleAlpha = 1f;
            girl1Alpha = 1f; titleAlpha = 0f; girl2Alpha = 0f; cardReveal = 0f; backReveal = 0f;
            mode = Mode.Hidden;
            animTimer.Stop();
            home.LockInput(false);
            home.Invalidate();
        }

        private void Redraw()
        {
            if (Visible) Invalidate();
            else home.Invalidate();
        }

        // ------------------------------------------------------------------
        // Text outlines (built with HomeScene's own font loader, so the font always matches)
        // ------------------------------------------------------------------
        private GraphicsPath MakeText(string text, float pointSize)
        {
            float em = pointSize * DeviceDpi / 72f;
            var layout = new RectangleF(0, 0, 4000f, 1000f);
            using var format = new StringFormat(StringFormat.GenericTypographic);

            float refCenterY;
            using (GraphicsPath refPath = home.BuildTextPath("Mx", em, layout, format))
            {
                RectangleF rb = refPath.GetBounds();
                refCenterY = rb.Top + rb.Height / 2f;
            }

            GraphicsPath path = home.BuildTextPath(text, em, layout, format);
            RectangleF b = path.GetBounds();
            using (var m = new Matrix())
            {
                m.Translate(-b.X, HomeScene.BarHeight / 2f - refCenterY);
                path.Transform(m);
            }
            return path;
        }

        private void EnsureBack()
        {
            int dpi = DeviceDpi;
            if (backPath != null && backBuiltSize == backFontSize && backBuiltDpi == dpi) return;

            backPath?.Dispose();
            backGlow?.Dispose(); backGlow = null;
            backPath = MakeText("Back", backFontSize);
            backBounds = backPath.GetBounds();
            backBuiltSize = backFontSize;
            backBuiltDpi = dpi;
        }

        private void EnsureBackGlow()
        {
            EnsureBack();
            if (backGlow != null || backPath == null) return;

            int gm = HomeScene.GlowMargin;
            RectangleF b = backBounds;
            int w = (int)Math.Ceiling(b.Width) + 2 * gm;
            int h = (int)Math.Ceiling(b.Height) + 2 * gm;

            var bmp = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
            using (var gg = Graphics.FromImage(bmp))
            {
                gg.SmoothingMode = SmoothingMode.AntiAlias;
                gg.TranslateTransform(gm - b.X, gm - b.Y);
                for (int k = 6; k >= 1; k--)
                {
                    using var pen = new Pen(Color.FromArgb(38, 0, 0, 0), k * 2) { LineJoin = LineJoin.Round };
                    gg.DrawPath(pen, backPath);
                }
            }
            backGlow = bmp;
        }

        private void EnsureTitle()
        {
            int dpi = DeviceDpi;
            if (titlePath != null && titleDpi == dpi) return;

            titlePath?.Dispose();
            float em = HomeScene.TitleSize * dpi / 72f;
            using var format = new StringFormat(StringFormat.GenericTypographic);
            titlePath = home.BuildTextPath(HomeScene.TitleText, em, new RectangleF(0, 0, 4000f, 1000f), format);
            titleBounds = titlePath.GetBounds();
            titleDpi = dpi;
        }

        // ------------------------------------------------------------------
        // Geometry
        // ------------------------------------------------------------------
        private RectangleF CardFull =>
            new RectangleF(Width * CardLeft + cardShift.X, Height * CardTop + cardShift.Y,
                           Width * CardWidth, Height * CardHeight);

        private PointF BackOffset =>
            new PointF(parallax.X * HomeScene.BarParallaxX[2], parallax.Y * HomeScene.BarParallaxY);

        private float BackTop => Height * BackCenterYFraction - HomeScene.BarHeight / 2f + BackOffset.Y;
        private float BackLeftFull => Width * BackLeftFraction + BackOffset.X;
        private float BackLeftNow => (Width + 24f) + (BackLeftFull - (Width + 24f)) * backReveal;
        private float BackRight => Width + 80f;

        // ------------------------------------------------------------------
        // Painting: background, Back bar, first girl, second girl, card, inner cards,
        // Back text, title, cover
        // ------------------------------------------------------------------
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            home.PaintBackgroundLayer(g);
            DrawBackBar(g);
            DrawFirstGirl(g);
            DrawSecondGirl(g);
            if (showInner && cardReveal >= 0.999f) DrawCardCached(g);
            else { DrawCard(g); DrawInnerCards(g); }      // while the card is still dropping / leaving
            DrawBackText(g);
            DrawTitle(g);
            home.PaintCoverLayer(g);
        }

        private void SetAlpha(float a)
        {
            alphaMatrix.Matrix33 = Clamp01(a);
            alphaAttr.SetColorMatrix(alphaMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
        }

        // the home character, drawn through an alpha so it can fade
        private void DrawFirstGirl(Graphics g)
        {
            if (girl1Alpha <= 0.002f) return;
            if (girl1Alpha >= 0.998f) { home.PaintCharacterLayer(g); return; }

            int w = Math.Max(1, Width), h = Math.Max(1, Height);
            if (charBuf == null || charBuf.Width != w || charBuf.Height != h)
            {
                charBuf?.Dispose();
                charBuf = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            }
            using (var gb = Graphics.FromImage(charBuf))
            {
                gb.Clear(Color.Transparent);
                gb.SmoothingMode = SmoothingMode.AntiAlias;
                home.PaintCharacterLayer(gb);
            }
            SetAlpha(girl1Alpha);
            g.DrawImage(charBuf, new Rectangle(0, 0, w, h), 0, 0, w, h, GraphicsUnit.Pixel, alphaAttr);
        }

        private Bitmap? BakeGirl()
        {
            if (girlImage == null || Width <= 0 || Height <= 0) return null;

            int h = Math.Max(1, (int)(Height * GirlHeightFraction));
            float scale = h / (float)girlImage.Height;
            int fullW = Math.Max(1, (int)(girlImage.Width * scale));
            int w = Math.Max(1, Math.Min(fullW, (int)(Width * GirlMaxWidthFraction)));

            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var gg = Graphics.FromImage(bmp))
            {
                gg.Clear(Color.Transparent);
                gg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                gg.DrawImage(girlImage, new Rectangle(0, 0, fullW, h));
            }

            // soft fade on the right edge (where she is cut off)
            int f = Math.Min(GirlFeather, w);
            if (f > 1)
            {
                var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                try
                {
                    int stride = data.Stride;
                    byte[] buf = new byte[Math.Abs(stride) * h];
                    Marshal.Copy(data.Scan0, buf, 0, buf.Length);
                    for (int y = 0; y < h; y++)
                    {
                        for (int x = w - f; x < w; x++)
                        {
                            float k = (w - 1 - x) / (float)f;
                            int idx = y * stride + x * 4 + 3;
                            buf[idx] = (byte)(buf[idx] * k);
                        }
                    }
                    Marshal.Copy(buf, 0, data.Scan0, buf.Length);
                }
                finally { bmp.UnlockBits(data); }
            }
            return bmp;
        }

        private void DrawSecondGirl(Graphics g)
        {
            if (girl2Alpha <= 0.002f || girlImage == null) return;
            girlBaked ??= BakeGirl();
            if (girlBaked == null) return;

            float x = -12f + parallax.X * 8f;
            float y = Height - girlBaked.Height + parallax.Y * 4f;
            var dest = new Rectangle((int)x, (int)y, girlBaked.Width, girlBaked.Height);

            if (girl2Alpha >= 0.998f) { g.DrawImage(girlBaked, dest); return; }
            SetAlpha(girl2Alpha);
            g.DrawImage(girlBaked, dest, 0, 0, girlBaked.Width, girlBaked.Height, GraphicsUnit.Pixel, alphaAttr);
        }

        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = Math.Max(0.01f, radius * 2f);
            d = Math.Min(d, Math.Min(r.Width, r.Height));
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // the card starts as a thin line at the top and drops down to its full height
        private void DrawCard(Graphics g)
        {
            if (cardReveal <= 0.002f) return;

            RectangleF full = CardFull;
            float h = Math.Max(3f, full.Height * cardReveal);
            var r = new RectangleF(full.X, full.Y, full.Width, h);
            float rad = Math.Min(Math.Max(8f, Width * CardRadiusFraction), h / 2f);

            for (int s = 0; s < 10; s++)
            {
                RectangleF sr = RectangleF.Inflate(r, s, s);
                sr.Offset(0, 3f);
                using GraphicsPath sp = RoundedRect(sr, rad + s);
                using var sb = new SolidBrush(Color.FromArgb(6, 0, 0, 0));
                g.FillPath(sb, sp);
            }

            using GraphicsPath path = RoundedRect(r, rad);
            using var brush = new SolidBrush(CardColor);
            g.FillPath(brush, path);
        }

        // Program / Memory / Output cards + the input box, sitting on the gray card.
        // Same look as the big card (rounded, soft shadow), just lighter.
        private void DrawInnerCards(Graphics g)
        {
            if (!showInner) return;

            float rad = Math.Max(8f, Width * CardRadiusFraction * 0.6f);
            RectangleF[] cards = { progCard, memCard, outCard };

            foreach (RectangleF r in cards)
            {
                if (r.Width <= 2f || r.Height <= 2f) continue;

                for (int s = 0; s < 5; s++)
                {
                    RectangleF sr = RectangleF.Inflate(r, s, s);
                    sr.Offset(0, 1.5f);
                    using GraphicsPath sp = RoundedRect(sr, rad + s);
                    using var sb = new SolidBrush(Color.FromArgb(7, 0, 0, 0));
                    g.FillPath(sb, sp);
                }
                using GraphicsPath path = RoundedRect(r, rad);
                using var fill = new SolidBrush(InnerColor);
                g.FillPath(fill, path);
            }

            if (pillRect.Width > 2f)
            {
                using GraphicsPath pp = RoundedRect(pillRect, pillRect.Height / 2f);
                using var pb = new SolidBrush(PillColor);
                g.FillPath(pb, pp);
            }

            // card titles in the same script font as Back
            Font tf = titleFont ?? Font;
            using var tb = new SolidBrush(Color.FromArgb(30, 30, 30));
            var oldHint = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            float ty = cardPad * 0.45f;
            g.DrawString("Program", tf, tb, progCard.X + cardPad, progCard.Y + ty);
            g.DrawString("Memory", tf, tb, memCard.X + cardPad, memCard.Y + ty);
            g.DrawString("Output", tf, tb, outCard.X + cardPad, outCard.Y + ty);
            g.TextRenderingHint = oldHint;
        }

        // The finished card (shadow + inner cards + titles) as one ready-made picture.
        // Rebuilt only when the window size or layout changes, otherwise just moved.
        private void DrawCardCached(Graphics g)
        {
            RectangleF full = CardFull;
            int w = (int)Math.Ceiling(full.Width) + 2 * CardCacheMargin;
            int h = (int)Math.Ceiling(full.Height) + 2 * CardCacheMargin;

            if (cardCache == null || cardCacheDirty || cardCache.Width != w || cardCache.Height != h)
            {
                cardCache?.Dispose();
                cardCache = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
                cardCacheOrigin = new Point((int)Math.Floor(full.X) - CardCacheMargin,
                                            (int)Math.Floor(full.Y) - CardCacheMargin);
                cardCacheShift = cardShift;

                using (var gg = Graphics.FromImage(cardCache))
                {
                    gg.SmoothingMode = SmoothingMode.AntiAlias;
                    gg.TranslateTransform(-cardCacheOrigin.X, -cardCacheOrigin.Y);
                    DrawCard(gg);
                    DrawInnerCards(gg);
                }
                cardCacheDirty = false;
            }

            g.DrawImageUnscaled(cardCache,
                cardCacheOrigin.X + (cardShift.X - cardCacheShift.X),
                cardCacheOrigin.Y + (cardShift.Y - cardCacheShift.Y));
        }

        private void DrawBackBar(Graphics g)
        {
            if (backReveal <= 0.001f) return;
            float x0 = BackLeftNow, x1 = BackRight;
            if (x1 - x0 < 2f) return;

            using var brush = new SolidBrush(Color.FromArgb(HomeScene.BarOpacity, home.BarColor));
            g.FillRectangle(brush, x0, BackTop, x1 - x0, HomeScene.BarHeight);
        }

        private void DrawBackText(Graphics g)
        {
            if (backReveal <= 0.001f) return;
            EnsureBack();
            if (backPath == null) return;

            float ox = BackLeftNow + HomeScene.TextPadding + parallax.X * HomeScene.TextExtraParallax;
            float oy = BackTop + parallax.Y * HomeScene.TextExtraParallax + HomeScene.MenuTextOffsetY;

            if (hoverBack && backReveal >= 0.999f)
            {
                EnsureBackGlow();
                if (backGlow != null)
                {
                    int gm = HomeScene.GlowMargin;
                    g.DrawImage(backGlow, new RectangleF(
                        ox + backBounds.X - gm, oy + backBounds.Y - gm, backGlow.Width, backGlow.Height));
                }
            }

            using var brush = new SolidBrush(Color.FromArgb((int)Math.Round(255f * backReveal), 0, 0, 0));
            var state = g.Save();
            g.TranslateTransform(ox, oy);
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.FillPath(brush, backPath);
            g.Restore(state);
        }

        private void DrawTitle(Graphics g)
        {
            if (titleAlpha <= 0.001f) return;
            EnsureTitle();
            if (titlePath == null) return;

            float x = Width * HomeScene.TitleLeft + parallax.X * HomeScene.TitleParallaxX - titleBounds.X;
            float y = Height * HomeScene.TitleTop + parallax.Y * HomeScene.TitleParallaxY - titleBounds.Y;

            using var brush = new SolidBrush(Color.FromArgb((int)Math.Round(255f * titleAlpha), 0, 0, 0));
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(x, y);
            g.FillPath(brush, titlePath);
            g.Restore(state);
        }

        // ------------------------------------------------------------------
        // Mouse: Back bar (hover glow + click "pop", then go back)
        // ------------------------------------------------------------------
        private bool HitBack(Point p)
        {
            if (backReveal < 0.999f) return false;
            var r = new RectangleF(BackLeftFull, BackTop - 4f, Width - BackLeftFull + 80f, HomeScene.BarHeight + 8f);
            return r.Contains(p);
        }

        private void ClearHover()
        {
            if (!hoverBack) return;
            hoverBack = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Interactive) { ClearHover(); return; }

            bool hit = HitBack(e.Location);
            if (hit != hoverBack)
            {
                hoverBack = hit;
                Cursor = hit ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            ClearHover();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || !Interactive || !HitBack(e.Location)) return;

            home.PlayClick();
            popStep = 0;
            popGrowing = true;
            popTimer.Start();
        }

        private void PopTimer_Tick(object? sender, EventArgs e)
        {
            popStep++;
            float t = (float)popStep / HomeScene.PopSteps;

            if (popGrowing)
            {
                backFontSize = HomeScene.BaseSize + (HomeScene.PopSize - HomeScene.BaseSize) * t;
                if (popStep >= HomeScene.PopSteps) { popGrowing = false; popStep = 0; }
            }
            else
            {
                backFontSize = HomeScene.PopSize - (HomeScene.PopSize - HomeScene.BaseSize) * t;
                if (popStep >= HomeScene.PopSteps)
                {
                    popTimer.Stop();
                    backFontSize = HomeScene.BaseSize;
                    Invalidate();
                    GoBack();
                    return;
                }
            }
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            girlBaked?.Dispose(); girlBaked = null;
            cardCacheDirty = true;
            if (mode == Mode.Open) LayoutControls();
            base.OnSizeChanged(e);
        }

        // ------------------------------------------------------------------
        // The Simpletron UI inside the card
        // ------------------------------------------------------------------
        private void BuildUi()
        {
            Color pink = home.BarColor;

            btnSample = MakeButton("Sample", pink, () => { txtProgram.Text = SampleProgram; });
            btnLoad = MakeButton("Load", pink, () => { StopRun(); LoadFromEditor(); });
            btnRun = MakeButton("Run", pink, ToggleRun);
            btnStep = MakeButton("Step", pink, StepOnce);
            btnReset = MakeButton("Reset", pink, ResetAll);

            lblRegs = MakeLabel(ContentAlignment.MiddleRight, InnerColor);

            // text boxes have no border of their own: they sit inside the inner cards
            // the box starts EMPTY: the sample is only a faint hint that disappears when you click in
            // (the "Sample" button still puts the sample in as real text)
            txtProgram = new HintTextBox
            {
                Multiline = true,
                AcceptsReturn = true,
                WordWrap = false,
                ScrollBars = ScrollBars.Both,
                BorderStyle = BorderStyle.None,
                BackColor = InnerColor,
                Hint = SampleProgram,
                Visible = false
            };
            Controls.Add(txtProgram); ctrls.Add(txtProgram);

            memView = new MemoryView(machine, pink) { Visible = false };
            Controls.Add(memView); ctrls.Add(memView);

            txtConsole = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                BackColor = InnerColor,
                Visible = false
            };
            Controls.Add(txtConsole); ctrls.Add(txtConsole);

            txtInput = new TextBox
            {
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = PillColor,
                Visible = false
            };
            txtInput.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.Handled = true;
                e.SuppressKeyPress = true;
                SubmitInput();
            };
            Controls.Add(txtInput); ctrls.Add(txtInput);
        }

        private PillButton MakeButton(string text, Color color, Action onClick)
        {
            var b = new PillButton(color, CardColor) { Text = text, Visible = false };
            b.Click += (s, e) => { home.PlayClick(); onClick(); };
            Controls.Add(b); ctrls.Add(b);
            return b;
        }

        private Label MakeLabel(ContentAlignment align, Color back)
        {
            var l = new Label
            {
                AutoSize = false,
                TextAlign = align,
                BackColor = back,
                ForeColor = Color.FromArgb(40, 40, 40),
                Visible = false
            };
            Controls.Add(l); ctrls.Add(l);
            return l;
        }

        private void ShowControls(bool show)
        {
            foreach (Control c in ctrls) c.Visible = show;
            showInner = show;
            Invalidate();
        }

        private static Rectangle R(float x, float y, float w, float h) =>
            new Rectangle((int)Math.Round(x), (int)Math.Round(y), Math.Max(1, (int)Math.Round(w)), Math.Max(1, (int)Math.Round(h)));

        private void LayoutControls()
        {
            RectangleF card = CardFull;
            float pad = Math.Max(10f, card.Width * 0.022f);
            float gap = Math.Max(6f, pad * 0.5f);
            int px = (int)Math.Max(11f, Math.Min(16f, card.Height / 32f));

            if (px != fontPx)
            {
                fontPx = px;
                Font newUi = new Font("Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel);
                Font newMono = new Font("Consolas", px, FontStyle.Regular, GraphicsUnit.Pixel);

                // buttons and card titles use the same script font as the Back bar
                Font newBtn = newUi, newTitle = newUi;
                if (scriptFamily != null)
                {
                    FontStyle st = FontStyle.Regular;
                    if (!scriptFamily.IsStyleAvailable(st))
                        st = scriptFamily.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Italic;
                    newBtn = new Font(scriptFamily, px * ButtonFontScale, st, GraphicsUnit.Pixel);
                    newTitle = new Font(scriptFamily, px * TitleFontScale, st, GraphicsUnit.Pixel);
                }
                foreach (PillButton b in new[] { btnSample, btnLoad, btnRun, btnStep, btnReset }) b.Font = newBtn;
                buttonFont?.Dispose(); titleFont?.Dispose();
                buttonFont = newBtn; titleFont = newTitle;

                lblRegs.Font = newMono;
                txtProgram.Font = newMono; txtConsole.Font = newMono; txtInput.Font = newMono;
                uiFont?.Dispose(); monoFont?.Dispose();
                uiFont = newUi; monoFont = newMono;
            }

            float ix = card.X + pad, iy = card.Y + pad;
            float iw = card.Width - 2 * pad, ih = card.Height - 2 * pad;

            // top strip: the pill buttons
            float sh = px * 2.2f;
            PillButton[] btns = { btnSample, btnLoad, btnRun, btnStep, btnReset };
            float bw = Math.Min(px * 5.8f, (iw * 0.62f - gap * 4f) / 5f);
            for (int i = 0; i < btns.Length; i++) btns[i].Bounds = R(ix + i * (bw + gap), iy, bw, sh);

            // body: three inner cards
            float by = iy + sh + gap;
            float bh = ih - sh - gap;
            float cp = Math.Max(8f, px * 0.9f);          // padding inside an inner card
            cardPad = cp;
            float titleH = px * 2.1f;                    // title row of an inner card
            float lw = iw * 0.27f;
            float rx = ix + lw + gap;
            float rw = iw - lw - gap;

            // Program card (left)
            progCard = new RectangleF(ix, by, lw, bh);
            txtProgram.Bounds = R(ix + cp, by + titleH, lw - 2 * cp, bh - titleH - cp);

            // Memory card (right, top): registers share the title row
            float memH = bh * 0.56f;
            memCard = new RectangleF(rx, by, rw, memH);
            lblRegs.Bounds = R(rx + rw * 0.22f, by + cp * 0.3f, rw * 0.78f - cp, titleH - cp * 0.3f);
            memView.Bounds = R(rx + cp, by + titleH, rw - 2 * cp, memH - titleH - cp);

            // Output card (right, bottom): console + rounded input box
            float oy = by + memH + gap;
            float outH = bh - memH - gap;
            outCard = new RectangleF(rx, oy, rw, outH);

            float pillH = px * 2.2f;
            pillRect = new RectangleF(rx + cp, oy + outH - cp - pillH, rw - 2 * cp, pillH);
            float consTop = oy + titleH;
            txtConsole.Bounds = R(rx + cp, consTop, rw - 2 * cp, pillRect.Y - cp * 0.6f - consTop);

            int th = txtInput.PreferredHeight;
            txtInput.Bounds = R(pillRect.X + px * 0.8f, pillRect.Y + (pillH - th) / 2f,
                                pillRect.Width - px * 1.6f, th);

            cardCacheDirty = true;
            Invalidate();
        }

        // ------------------------------------------------------------------
        // Simpletron logic (buttons)
        // ------------------------------------------------------------------
        private void AppendLine(string s)
        {
            txtConsole.AppendText(s + Environment.NewLine);
        }

        private void RefreshView()
        {
            memView.Invalidate();
            lblRegs.Text =
                $"ACC {SimpletronMachine.Format(machine.Accumulator)}  IC {machine.InstructionCounter:00}  " +
                $"IR {SimpletronMachine.Format(machine.InstructionRegister)}  OP {machine.OperationCode:00}  " +
                $"OPR {machine.Operand:00}";

            btnRun.Text = running ? "Stop" : "Run";
            txtInput.ReadOnly = machine.Status != SimpletronMachine.State.WaitingInput;
        }

        private static string StripComment(string s)
        {
            int c = s.IndexOfAny(new[] { ';', '#' });
            if (c >= 0) s = s.Substring(0, c);
            int d = s.IndexOf("//", StringComparison.Ordinal);
            if (d >= 0) s = s.Substring(0, d);
            return s.Trim();
        }

        // Reads the editor: one word per line, optional "NN:" / "NN ?" address prefix,
        // comments after ; # or //, and -99999 ends the program.
        // any syntax error in the program box plays the error voice
        private bool LoadFromEditor()                                  // <-- NEW (wrapper)
        {
            bool ok = LoadFromEditorCore();
            if (!ok) resultSound.PlayError();
            return ok;
        }

        private bool LoadFromEditorCore()                              // <-- NEW (your old LoadFromEditor, renamed)
        {
            int[] image = new int[SimpletronMachine.MemorySize];
            int next = 0;
            string[] lines = txtProgram.Text.Replace("\r\n", "\n").Split('\n');

            for (int n = 0; n < lines.Length; n++)
            {
                string line = StripComment(lines[n]);
                if (line.Length == 0) continue;

                string valText = line;
                int sep = line.IndexOfAny(new[] { ':', '?' });
                if (sep >= 0)
                {
                    string addrText = line.Substring(0, sep).Trim();
                    valText = line.Substring(sep + 1).Trim();
                    if (!int.TryParse(addrText, NumberStyles.None, CultureInfo.InvariantCulture, out int addr) ||
                        addr < 0 || addr >= SimpletronMachine.MemorySize)
                    {
                        AppendLine($"*** Line {n + 1}: bad address \"{addrText}\" (use 00-99) ***");
                        return false;
                    }
                    next = addr;
                }

                if (!int.TryParse(valText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int v))
                {
                    AppendLine($"*** Line {n + 1}: \"{valText}\" is not a number ***");
                    return false;
                }
                if (v == -99999) break;                                   // sentinel
                if (v < SimpletronMachine.MinWord || v > SimpletronMachine.MaxWord)
                {
                    AppendLine($"*** Line {n + 1}: word must be -9999 to +9999 ***");
                    return false;
                }
                if (next >= SimpletronMachine.MemorySize)
                {
                    AppendLine("*** Program is too big (memory holds 100 words) ***");
                    return false;
                }
                image[next++] = v;
            }

            machine.LoadProgram(image);
            promptShown = false;
            AppendLine("*** Program loaded ***");
            RefreshView();
            return true;
        }

        private bool EnsureLoaded()
        {
            if (machine.Status == SimpletronMachine.State.Ready ||
                machine.Status == SimpletronMachine.State.WaitingInput) return true;
            return LoadFromEditor();
        }

        private void ToggleRun()
        {
            if (running) { StopRun(); return; }
            if (!EnsureLoaded()) return;

            running = true;
            if (machine.Status == SimpletronMachine.State.Ready) runTimer.Start();
            AfterSteps();
        }

        private void StepOnce()
        {
            if (running) return;                 // press Stop first
            if (!EnsureLoaded()) return;
            machine.Step();
            AfterSteps();
        }

        private void RunTimer_Tick(object? sender, EventArgs e)
        {
            for (int i = 0; i < 300 && machine.Status == SimpletronMachine.State.Ready; i++) machine.Step();
            AfterSteps();
        }

        private void AfterSteps()
        {
            if (machine.Status == SimpletronMachine.State.WaitingInput)
            {
                runTimer.Stop();                 // resumes after the number is entered
                if (!promptShown)
                {
                    promptShown = true;
                    AppendLine($"? Enter an integer for memory {machine.PendingReadAddress:00}:");
                }
                RefreshView();
                txtInput.Focus();
            }
            else if (machine.Status != SimpletronMachine.State.Ready)
            {
                if (machine.Status == SimpletronMachine.State.Halted) resultSound.PlaySuccess();       // <-- NEW
                else if (machine.Status == SimpletronMachine.State.Error) resultSound.PlayError();     // <-- NEW
                StopRun();
            }
            else RefreshView();
        }

        private void StopRun()
        {
            running = false;
            runTimer.Stop();
            RefreshView();
        }

        private void SubmitInput()
        {
            if (machine.Status != SimpletronMachine.State.WaitingInput) return;

            string s = txtInput.Text.Trim();
            if (!int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int v) ||
                !machine.ProvideInput(v))
            {
                AppendLine("*** Enter an integer from -9999 to +9999 ***");
                resultSound.PlayError();                                // <-- NEW
                txtInput.SelectAll();
                return;
            }

            AppendLine("> " + SimpletronMachine.Format(v));
            txtInput.Clear();
            promptShown = false;
            RefreshView();
            if (running) runTimer.Start();
        }

        private void ResetAll()
        {
            StopRun();
            machine.Reset();
            promptShown = false;
            txtConsole.Clear();
            txtInput.Clear();
            RefreshView();
        }

        // ------------------------------------------------------------------
        // Rounded pink pill button (anti-aliased, hover + pressed look, script font)
        // ------------------------------------------------------------------
        private sealed class PillButton : Control
        {
            private readonly Color fill, hoverFill, downFill, behind;
            private bool hover, down;

            public PillButton(Color fill, Color behind)
            {
                this.fill = fill;
                this.behind = behind;
                hoverFill = ControlPaint.Dark(fill, 0.06f);
                downFill = ControlPaint.Dark(fill, 0.12f);

                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);
                DoubleBuffered = true;
                TabStop = false;
                Cursor = Cursors.Hand;
                BackColor = behind;
            }

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                Invalidate();
            }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(behind);
                g.SmoothingMode = SmoothingMode.AntiAlias;

                var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                using (GraphicsPath p = RoundedRect(r, r.Height / 2f))
                using (var b = new SolidBrush(down ? downFill : hover ? hoverFill : fill))
                    g.FillPath(b, p);

                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using var fmt = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                    FormatFlags = StringFormatFlags.NoWrap
                };
                var tr = new RectangleF(0, down ? 1f : 0f, Width, Height);
                g.DrawString(Text, Font, Brushes.Black, tr, fmt);
            }
        }

        // ------------------------------------------------------------------
        // The 10 x 10 memory grid (no grid lines: striped rows, pink "next instruction" pill)
        // ------------------------------------------------------------------
        private sealed class MemoryView : Control
        {
            private readonly SimpletronMachine machine;
            private readonly Color accent;

            public MemoryView(SimpletronMachine machine, Color accent)
            {
                this.machine = machine;
                this.accent = accent;
                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);
                DoubleBuffered = true;
                BackColor = InnerColor;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(BackColor);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                float cw = Width / 11f, ch = Height / 11f;
                float em = Math.Max(7f, Math.Min((cw - 3f) / 2.95f, ch * 0.78f));
                using var font = new Font("Consolas", em, FontStyle.Regular, GraphicsUnit.Pixel);
                using var head = new SolidBrush(Color.FromArgb(130, 130, 130));
                using var dark = new SolidBrush(Color.Black);
                using var faint = new SolidBrush(Color.FromArgb(170, 170, 170));
                using var hi = new SolidBrush(accent);
                using var stripe = new SolidBrush(Color.FromArgb(244, 244, 244));
                using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

                for (int c = 0; c < 10; c++)
                    g.DrawString(c.ToString(), font, head, new RectangleF((c + 1) * cw, 0, cw, ch), fmt);

                for (int r = 0; r < 10; r++)
                {
                    if (r % 2 == 1)
                    {
                        using GraphicsPath sp = RoundedRect(new RectangleF(0, (r + 1) * ch + 1, Width, ch - 2), 6f);
                        g.FillPath(stripe, sp);
                    }

                    g.DrawString((r * 10).ToString("00"), font, head, new RectangleF(0, (r + 1) * ch, cw, ch), fmt);

                    for (int c = 0; c < 10; c++)
                    {
                        int addr = r * 10 + c;
                        var cell = new RectangleF((c + 1) * cw, (r + 1) * ch, cw, ch);
                        bool next = machine.Status != SimpletronMachine.State.Idle && addr == machine.InstructionCounter;
                        if (next)
                        {
                            using GraphicsPath hp = RoundedRect(RectangleF.Inflate(cell, -2f, -1f), Math.Min(ch / 2f, 8f));
                            g.FillPath(hi, hp);
                        }

                        int w = machine.Memory[addr];
                        g.DrawString(SimpletronMachine.Format(w), font, w == 0 && !next ? faint : dark, cell, fmt);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animTimer.Dispose();
                popTimer.Dispose();
                runTimer.Dispose();
                resultSound.Dispose();                                  // <-- NEW
                titlePath?.Dispose();
                backPath?.Dispose();
                backGlow?.Dispose();
                girlBaked?.Dispose();
                cardCache?.Dispose();
                charBuf?.Dispose();
                girlImage?.Dispose();
                alphaAttr.Dispose();
                uiFont?.Dispose();
                monoFont?.Dispose();
                buttonFont?.Dispose();
                titleFont?.Dispose();
                scriptFonts.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}