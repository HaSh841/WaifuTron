using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using WaifuTron.HOME;

namespace WaifuTron.MENU
{
    // The "Menu-Settings" page. It lives in the same window as the home screen:
    //
    //   Open()    plays your sample animation:
    //             home bars slide out  ->  "WaifuTron" fades out  ->  "Menu-Settings" fades in
    //             ->  the four menu bars slide in one after another
    //   GoBack()  plays the same thing in reverse and returns to the home screen.
    //
    // The look is NOT redone here: background pictures, character, bar colour, bar size,
    // font and title position are all taken from HomeScene, so changing them there changes
    // the menu too.
    //
    // Bars:  Parallax / BGM / SFx are sliders (the bar itself is the meter, 0 - 100,
    //        click or drag on it).  Back is a normal button bar.
    internal sealed class MenuScene : Control
    {
        // ================== SETTINGS YOU CAN TWEAK ==================

        private const string TitleText = "Menu-Settings";

        // ---- Bars ----
        // Where each bar starts, as a fraction of the window width (same staggered look as the
        // home bars, continued for the 4th bar)
        private static readonly float[] BarStart = { 0.15f, 0.23f, 0.30f, 0.37f };
        // Where each bar ends = where a slider reads 100. Pixels past the left edge of the
        // character area (she covers the end of the bar, like on the home screen).
        private const float BarEndInsideCharacter = 300f;
        // The unfilled part of a slider, as a fraction of the normal bar opacity
        private const float TrackOpacity = 0.35f;
        // Gap between the word (e.g. "Parallax") and its number
        private const float ValueGap = 22f;

        // ---- Transition (timings measured from your sample video, in seconds) ----
        private const float TransitionSpeed = 1f;       // 1 = same speed as the sample, 2 = twice as fast
        private const float BarOutDuration = 0.50f;     // one bar sliding out (starts slow, ends fast)
        private const float BarOutStagger = 0.12f;      // delay between one bar and the next one
        private const float TitleOutDuration = 0.40f;   // old title fading out
        private const float TitleGap = 0.05f;           // pause before the new title starts
        private const float TitleInDuration = 0.80f;    // new title fading in
        private const float BarInDelay = 0.60f;         // new bars start this long after the new title starts
        private const float BarInDuration = 0.70f;      // one bar sliding in (starts fast, ends slow)
        private const float BarInStagger = 0.30f;       // delay between one bar and the next one

        // =============================================================

        private enum Mode { Hidden, ToMenu, Menu, ToHome }

        private sealed class Row
        {
            public string Label = "";
            public bool IsSlider;
            public bool ClickOnRelease;            // SFx: play the click when you let go, so you hear the new volume
            public Func<int>? Get;
            public Action<int>? Set;

            public float Reveal;                   // 0 = hidden, 1 = fully out (animated by the transition)
            public float FontSize = HomeScene.BaseSize;

            // cached drawing data (rebuilt only when the size or DPI changes)
            public GraphicsPath? LabelPath;
            public RectangleF LabelBounds;
            public float BuiltSize = -1f;
            public int BuiltDpi = -1;
            public Bitmap? Glow;

            public GraphicsPath? ValuePath;
            public RectangleF ValueBounds;
            public int ValueBuilt = -1;
            public int ValueDpi = -1;

            public void ResetLabel()
            {
                LabelPath?.Dispose(); LabelPath = null;
                Glow?.Dispose(); Glow = null;
                BuiltSize = -1f;
            }

            public void ResetAll()
            {
                ResetLabel();
                ValuePath?.Dispose(); ValuePath = null;
                ValueBuilt = -1;
            }
        }

        private struct Plan
        {
            public int OutCount, InCount;
            public float TitleOutStart, SwitchTime, TitleInStart, InStart, Total;
        }

        private readonly HomeScene home;
        private readonly int homeRows;
        private readonly List<Row> rows = new List<Row>();
        private const int BackIndex = 3;

        private Mode mode = Mode.Hidden;
        private Plan plan;
        private bool switched;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long transStart;
        private readonly System.Windows.Forms.Timer animTimer =
            new System.Windows.Forms.Timer { Interval = 15 };

        private float menuTitleAlpha;
        private GraphicsPath? titlePath;
        private RectangleF titleBounds;
        private int titleDpi = -1;

        private PointF parallax;
        private int hoverIndex = -1;
        private int dragIndex = -1;

        private readonly System.Windows.Forms.Timer popTimer =
            new System.Windows.Forms.Timer { Interval = 12 };
        private int popIndex = -1;
        private int popStep;
        private bool popGrowing;

        // -1..1 on each axis, set from HomeForm (already multiplied by the Parallax setting)
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public PointF Parallax
        {
            get => parallax;
            set
            {
                if (value == parallax) return;
                parallax = value;
                if (Visible && dragIndex < 0 && mode == Mode.Menu)
                    UpdateHover(PointToClient(Cursor.Position));   // bars drift, keep hover correct
                if (Visible) Invalidate();
            }
        }

        // homeRowCount = how many bars the home screen has (Start / Menu / Exit = 3)
        public MenuScene(HomeScene home, int homeRowCount)
        {
            this.home = home;
            homeRows = Math.Max(0, Math.Min(homeRowCount, home.BarReveal.Length));

            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            DoubleBuffered = true;
            BackColor = Color.White;
            TabStop = false;

            rows.Add(new Row
            {
                Label = "Parallax",
                IsSlider = true,
                Get = () => AppSettings.Parallax,
                Set = v => AppSettings.Parallax = v
            });
            rows.Add(new Row
            {
                Label = "BGM",
                IsSlider = true,
                Get = () => AppSettings.Bgm,
                Set = v => AppSettings.Bgm = v
            });
            rows.Add(new Row
            {
                Label = "SFx",
                IsSlider = true,
                ClickOnRelease = true,
                Get = () => AppSettings.Sfx,
                Set = v => AppSettings.Sfx = v
            });
            rows.Add(new Row { Label = "Back" });          // index 3 = BackIndex

            animTimer.Tick += AnimTimer_Tick;
            popTimer.Tick += PopTimer_Tick;
        }

        // ------------------------------------------------------------------
        // Public: open / close the page
        // ------------------------------------------------------------------
        public void Open()
        {
            if (mode != Mode.Hidden) return;
            home.LockInput(true);
            StartTransition(Mode.ToMenu, homeRows, rows.Count);
        }

        public void GoBack()
        {
            if (!Interactive) return;
            ClearHover();
            StartTransition(Mode.ToHome, rows.Count, homeRows);
        }

        private bool Interactive => mode == Mode.Menu && !home.IsBusy && !popTimer.Enabled;

        // ------------------------------------------------------------------
        // Transition (the sample animation)
        // ------------------------------------------------------------------
        private static float Clamp01(float v) => Math.Max(0f, Math.Min(1f, v));

        private static float Smooth(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // bars sliding OUT: slow start, fast finish (fitted to the video)
        private static float EaseIn(float t)
        {
            t = Clamp01(t);
            return 0.5f * (Smooth(t) + t * t);
        }

        // bars sliding IN / fades: quick start, soft landing (fitted to the video)
        private static float EaseOut(float t)
        {
            t = Clamp01(t);
            return 0.5f * (Smooth(t) + (1f - (1f - t) * (1f - t)));
        }

        private static Plan MakePlan(int outCount, int inCount)
        {
            var p = new Plan { OutCount = outCount, InCount = inCount };
            float outEnd = Math.Max(0, outCount - 1) * BarOutStagger + BarOutDuration;
            p.TitleOutStart = outEnd;                           // title goes once the last bar is gone
            p.SwitchTime = outEnd + TitleOutDuration;           // old page completely empty -> swap painters
            p.TitleInStart = p.SwitchTime + TitleGap;
            p.InStart = p.TitleInStart + BarInDelay;
            p.Total = p.InStart + Math.Max(0, inCount - 1) * BarInStagger + BarInDuration;
            return p;
        }

        private void StartTransition(Mode m, int outCount, int inCount)
        {
            mode = m;
            plan = MakePlan(outCount, inCount);
            switched = false;
            transStart = clock.ElapsedMilliseconds;
            animTimer.Interval = 15;
            animTimer.Start();
        }

        private void ApplyTransition(float t, bool forward)
        {
            // old bars slide out (top one first)
            for (int k = 0; k < plan.OutCount; k++)
            {
                float v = 1f - EaseIn((t - k * BarOutStagger) / BarOutDuration);
                if (forward) home.BarReveal[k] = v; else rows[k].Reveal = v;
            }
            // new bars slide in (top one first)
            for (int k = 0; k < plan.InCount; k++)
            {
                float v = EaseOut((t - plan.InStart - k * BarInStagger) / BarInDuration);
                if (forward) rows[k].Reveal = v; else home.BarReveal[k] = v;
            }
            // titles: the old one fades out completely, then the new one fades in
            float titleOut = 1f - Clamp01((t - plan.TitleOutStart) / TitleOutDuration);
            float titleIn = EaseOut((t - plan.TitleInStart) / TitleInDuration);
            if (forward) { home.TitleAlpha = titleOut; menuTitleAlpha = titleIn; }
            else { menuTitleAlpha = titleOut; home.TitleAlpha = titleIn; }
        }

        private void AnimTimer_Tick(object? sender, EventArgs e)
        {
            if (mode == Mode.ToMenu || mode == Mode.ToHome)
            {
                bool forward = mode == Mode.ToMenu;
                float t = (clock.ElapsedMilliseconds - transStart) / 1000f * TransitionSpeed;
                ApplyTransition(t, forward);

                // When the old page is completely empty, hand painting over to the other control.
                // Both draw the same background + character, so nothing visibly changes.
                if (!switched && t >= plan.SwitchTime)
                {
                    switched = true;
                    if (forward) { Visible = true; BringToFront(); }
                    else Visible = false;
                }

                if (t >= plan.Total) FinishTransition(forward);
            }

            Redraw();
        }

        private void FinishTransition(bool forward)
        {
            if (forward)
            {
                Visible = true;
                BringToFront();
                for (int k = 0; k < homeRows; k++) home.BarReveal[k] = 0f;
                home.TitleAlpha = 0f;
                foreach (var r in rows) r.Reveal = 1f;
                menuTitleAlpha = 1f;
                mode = Mode.Menu;
                animTimer.Interval = 33;                 // idle: just keep the background alive
            }
            else
            {
                Visible = false;
                for (int k = 0; k < homeRows; k++) home.BarReveal[k] = 1f;
                home.TitleAlpha = 1f;
                foreach (var r in rows) r.Reveal = 0f;
                menuTitleAlpha = 0f;
                mode = Mode.Hidden;
                animTimer.Stop();
                home.LockInput(false);
                home.Invalidate();
            }
        }

        // whichever control is currently on top is the one that must repaint
        private void Redraw()
        {
            if (Visible) Invalidate();
            else home.Invalidate();
        }

        // ------------------------------------------------------------------
        // Geometry (same formulas as the home bars, but for 4 bars)
        // ------------------------------------------------------------------
        private static float Param(float[] values, int i) => values[Math.Min(i, values.Length - 1)];

        private float BarTop(int i)
        {
            int n = Math.Max(1, rows.Count);
            float total = n * HomeScene.BarHeight + (n - 1) * HomeScene.BarGap;
            float top = Height * HomeScene.BarsVerticalCenter - total / 2f;
            top = Math.Min(top, Height - total - 30f);
            return top + i * (HomeScene.BarHeight + HomeScene.BarGap);
        }

        private PointF BarOffset(int i) =>
            new PointF(parallax.X * Param(HomeScene.BarParallaxX, i), parallax.Y * HomeScene.BarParallaxY);

        // left end of the bar when fully out (= the 0 of a slider)
        private float StartX(int i) => Width * Param(BarStart, i) + BarOffset(i).X;

        // right end of the bar (= the 100 of a slider), hidden behind the character
        private float EndX(int i) => home.PanelLeftX + BarEndInsideCharacter + BarOffset(i).X;

        // left end right now (slides in/out with Reveal)
        private float LeftX(int i)
        {
            float end = EndX(i);
            return end - (end - StartX(i)) * rows[i].Reveal;
        }

        private PointF TextOrigin(int i)
        {
            PointF o = BarOffset(i);
            return new PointF(
                LeftX(i) + HomeScene.TextPadding + parallax.X * HomeScene.TextExtraParallax,
                BarTop(i) + o.Y + parallax.Y * HomeScene.TextExtraParallax + HomeScene.MenuTextOffsetY);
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
                m.Translate(-b.X, HomeScene.BarHeight / 2f - refCenterY);   // ink starts at x=0, centred on the bar
                path.Transform(m);
            }
            return path;
        }

        private void EnsureRow(Row row)
        {
            int dpi = DeviceDpi;
            if (row.LabelPath != null && row.BuiltSize == row.FontSize && row.BuiltDpi == dpi) return;

            row.ResetLabel();
            row.LabelPath = MakeText(row.Label, row.FontSize);
            row.LabelBounds = row.LabelPath.GetBounds();
            row.BuiltSize = row.FontSize;
            row.BuiltDpi = dpi;
        }

        private void EnsureValue(Row row)
        {
            if (row.Get == null) return;
            int v = row.Get();
            int dpi = DeviceDpi;
            if (row.ValuePath != null && row.ValueBuilt == v && row.ValueDpi == dpi) return;

            row.ValuePath?.Dispose();
            row.ValuePath = MakeText(v.ToString(), HomeScene.BaseSize);
            row.ValueBounds = row.ValuePath.GetBounds();
            row.ValueBuilt = v;
            row.ValueDpi = dpi;
        }

        private void EnsureGlow(Row row)
        {
            EnsureRow(row);
            if (row.Glow != null || row.LabelPath == null) return;

            int gm = HomeScene.GlowMargin;
            RectangleF b = row.LabelBounds;
            int w = (int)Math.Ceiling(b.Width) + 2 * gm;
            int h = (int)Math.Ceiling(b.Height) + 2 * gm;

            var bmp = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
            using (var gg = Graphics.FromImage(bmp))
            {
                gg.SmoothingMode = SmoothingMode.AntiAlias;
                gg.TranslateTransform(gm - b.X, gm - b.Y);
                for (int k = 6; k >= 1; k--)
                {
                    using var pen = new Pen(Color.FromArgb(22, 0, 0, 0), k * 2) { LineJoin = LineJoin.Round };
                    gg.DrawPath(pen, row.LabelPath);
                }
            }
            row.Glow = bmp;
        }

        private void EnsureTitle()
        {
            int dpi = DeviceDpi;
            if (titlePath != null && titleDpi == dpi) return;

            titlePath?.Dispose();
            float em = HomeScene.TitleSize * dpi / 72f;
            using var format = new StringFormat(StringFormat.GenericTypographic);
            titlePath = home.BuildTextPath(TitleText, em, new RectangleF(0, 0, 4000f, 1000f), format);
            titleBounds = titlePath.GetBounds();
            titleDpi = dpi;
        }

        // ------------------------------------------------------------------
        // Painting - same order as the home screen:
        // background, bars, character (feathered edge fades the bars), text, title, black cover
        // ------------------------------------------------------------------
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            home.PaintBackgroundLayer(g);
            for (int i = 0; i < rows.Count; i++) DrawBar(g, i);
            home.PaintCharacterLayer(g);
            for (int i = 0; i < rows.Count; i++) DrawText(g, i);
            DrawTitle(g);
            home.PaintCoverLayer(g);
        }

        private void DrawBar(Graphics g, int i)
        {
            Row row = rows[i];
            if (row.Reveal <= 0.001f) return;

            float top = BarTop(i) + BarOffset(i).Y;
            float x0 = LeftX(i);
            float x1 = EndX(i);
            if (x1 - x0 < 2f) return;

            using var solid = new SolidBrush(Color.FromArgb(HomeScene.BarOpacity, home.BarColor));

            if (!row.IsSlider)
            {
                g.FillRectangle(solid, x0, top, x1 - x0, HomeScene.BarHeight);
                return;
            }

            // slider: solid part = the value, lighter part = what is left up to 100
            float fillX = x0 + (x1 - x0) * (row.Get!() / 100f);
            if (fillX - x0 >= 1f)
                g.FillRectangle(solid, x0, top, fillX - x0, HomeScene.BarHeight);
            if (x1 - fillX >= 1f)
            {
                int trackAlpha = (int)Math.Round(HomeScene.BarOpacity * TrackOpacity);
                using var track = new SolidBrush(Color.FromArgb(trackAlpha, home.BarColor));
                g.FillRectangle(track, fillX, top, x1 - fillX, HomeScene.BarHeight);
            }
        }

        private void DrawText(Graphics g, int i)
        {
            Row row = rows[i];
            if (row.Reveal <= 0.001f) return;

            EnsureRow(row);
            if (row.LabelPath == null) return;

            PointF o = TextOrigin(i);

            if (i == hoverIndex && row.Reveal >= 0.999f)
            {
                EnsureGlow(row);
                if (row.Glow != null)
                {
                    int gm = HomeScene.GlowMargin;
                    g.DrawImage(row.Glow, new RectangleF(
                        o.X + row.LabelBounds.X - gm,
                        o.Y + row.LabelBounds.Y - gm,
                        row.Glow.Width, row.Glow.Height));
                }
            }

            using var brush = new SolidBrush(Color.FromArgb((int)Math.Round(255f * row.Reveal), 0, 0, 0));

            var state = g.Save();
            g.TranslateTransform(o.X, o.Y);
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.FillPath(brush, row.LabelPath);

            if (row.IsSlider)
            {
                EnsureValue(row);
                if (row.ValuePath != null)
                {
                    g.TranslateTransform(row.LabelBounds.X + row.LabelBounds.Width + ValueGap, 0f);
                    g.FillPath(brush, row.ValuePath);
                }
            }
            g.Restore(state);
        }

        private void DrawTitle(Graphics g)
        {
            if (menuTitleAlpha <= 0.001f) return;
            EnsureTitle();
            if (titlePath == null) return;

            float x = Width * HomeScene.TitleLeft + parallax.X * HomeScene.TitleParallaxX - titleBounds.X;
            float y = Height * HomeScene.TitleTop + parallax.Y * HomeScene.TitleParallaxY - titleBounds.Y;

            using var brush = new SolidBrush(Color.FromArgb((int)Math.Round(255f * menuTitleAlpha), 0, 0, 0));

            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(x, y);
            g.FillPath(brush, titlePath);
            g.Restore(state);
        }

        // ------------------------------------------------------------------
        // Mouse: hover glow, slider drag, Back click
        // ------------------------------------------------------------------
        private int HitTest(Point p)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Reveal < 0.999f) continue;
                float x0 = StartX(i), x1 = EndX(i);
                float top = BarTop(i) + BarOffset(i).Y - 4f;
                var r = new RectangleF(x0, top, x1 - x0, HomeScene.BarHeight + 8f);
                if (r.Contains(p)) return i;
            }
            return -1;
        }

        private void ClearHover()
        {
            if (hoverIndex == -1) return;
            hoverIndex = -1;
            Cursor = Cursors.Default;
            Invalidate();
        }

        private void UpdateHover(Point p)
        {
            if (!Interactive) { ClearHover(); return; }

            int found = HitTest(p);
            if (found != hoverIndex)
            {
                hoverIndex = found;
                Cursor = found >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        // x position of the mouse -> 0..100 on that bar
        private void SetFromX(int i, int mouseX)
        {
            float x0 = StartX(i), x1 = EndX(i);
            if (x1 - x0 < 1f) return;
            int v = (int)Math.Round((mouseX - x0) / (x1 - x0) * 100f);
            rows[i].Set?.Invoke(Math.Max(0, Math.Min(100, v)));
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragIndex >= 0) { SetFromX(dragIndex, e.X); return; }
            UpdateHover(e.Location);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (dragIndex < 0) ClearHover();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Interactive) return;

            int i = HitTest(e.Location);
            if (i < 0 || !rows[i].IsSlider) return;

            dragIndex = i;
            Capture = true;
            SetFromX(i, e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragIndex < 0) return;

            int i = dragIndex;
            dragIndex = -1;
            Capture = false;
            if (rows[i].ClickOnRelease) home.PlayClick();
            UpdateHover(e.Location);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left || !Interactive) return;

            int i = HitTest(e.Location);
            if (i != BackIndex) return;                 // sliders are handled by mouse down / move / up

            home.PlayClick();
            popIndex = i;
            popStep = 0;
            popGrowing = true;
            popTimer.Start();
        }

        // little "pop" on the Back text (same as the home buttons), then go back
        private void PopTimer_Tick(object? sender, EventArgs e)
        {
            if (popIndex < 0 || popIndex >= rows.Count) { popTimer.Stop(); return; }

            Row row = rows[popIndex];
            popStep++;
            float t = (float)popStep / HomeScene.PopSteps;

            if (popGrowing)
            {
                row.FontSize = HomeScene.BaseSize + (HomeScene.PopSize - HomeScene.BaseSize) * t;
                if (popStep >= HomeScene.PopSteps) { popGrowing = false; popStep = 0; }
            }
            else
            {
                row.FontSize = HomeScene.PopSize - (HomeScene.PopSize - HomeScene.BaseSize) * t;
                if (popStep >= HomeScene.PopSteps)
                {
                    popTimer.Stop();
                    row.FontSize = HomeScene.BaseSize;
                    popIndex = -1;
                    Invalidate();
                    GoBack();
                    return;
                }
            }
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animTimer.Dispose();
                popTimer.Dispose();
                titlePath?.Dispose();
                foreach (var r in rows) r.ResetAll();
            }
            base.Dispose(disposing);
        }
    }
}