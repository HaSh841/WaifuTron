using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace WaifuTron.HOME
{
    // Landscape-oriented home screen (16:9), white background, character on the right side.
    // Three text-only menu items stacked tightly in the center.
    public class HomeForm : Form
    {
        // Name of your character image inside the RESOURCES folder
        private const string CharacterFile = "wife2.png";

        public HomeForm()
        {
            // ---- Landscape window setup ----
            Text = "WaifuTron - Home";
            ClientSize = new Size(1280, 720);
            MinimumSize = new Size(960, 540);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;

            // ---- Layout: empty space above/below keeps the stack centered ----
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = Color.White
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            Controls.Add(layout);

            // ---- Character on the side (head-to-waist, zoomed) ----
            // Put your image in the RESOURCES folder and set its
            // "Copy to Output Directory" property to "Copy if newer".
            string characterPath = Path.Combine(AppContext.BaseDirectory, "RESOURCES", CharacterFile);
            var character = new CharacterView(characterPath)
            {
                Dock = DockStyle.Right,
                Width = 400
            };
            Controls.Add(character);
            layout.BringToFront();   // menu fills the space left over by the character

            // ---- Menu items ----
            var startItem = new TextButton("Start");
            startItem.SetAction(StartAction);
            layout.Controls.Add(startItem, 0, 1);

            var menuItem = new TextButton("Menu");
            menuItem.SetAction(MenuAction);
            layout.Controls.Add(menuItem, 0, 2);

            var exitItem = new TextButton("Exit");
            exitItem.SetAction(Close);
            layout.Controls.Add(exitItem, 0, 3);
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

        // Shows only the top part of an image (head to waist), zoomed to fill the panel.
        private class CharacterView : Control
        {
            // How much of the image height to show, measured from the top.
            // 0.55 = roughly head to waist for a full-body picture.
            // Lower = more zoomed in (head/chest), higher = shows more of the body.
            private const float VisibleHeightFraction = 0.55f;

            // Nudge the crop: horizontal (left/right) and vertical (down) as a
            // fraction of the image size. Example: 0.05f moves the view 5% over.
            private const float OffsetX = 0.06f;
            private const float OffsetY = 0f;

            // Width (in pixels) of the soft fade on the left edge of the character.
            // Bigger = softer/longer fade, 0 = hard cut like before.
            private const float FeatherWidth = 160f;

            private readonly Image? image;

            public CharacterView(string path)
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw, true);
                BackColor = Color.White;

                if (File.Exists(path))
                {
                    // copy into memory so the file isn't locked while the app runs
                    using var temp = Image.FromFile(path);
                    image = new Bitmap(temp);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(BackColor);

                if (image == null)
                {
                    TextRenderer.DrawText(g, "Character image not found.\nPut it in RESOURCES.",
                        Font, ClientRectangle, Color.Gray,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    return;
                }
                if (Width <= 0 || Height <= 0) return;

                // Crop the top part of the image so it matches the panel's shape
                float srcH = image.Height * VisibleHeightFraction;
                float srcW = srcH * Width / Height;
                if (srcW > image.Width)           // image too narrow: fit width instead
                {
                    srcW = image.Width;
                    srcH = srcW * Height / Width;
                }

                float srcX = (image.Width - srcW) / 2f + image.Width * OffsetX;
                float srcY = image.Height * OffsetY;
                srcX = Math.Max(0, Math.Min(srcX, image.Width - srcW));
                srcY = Math.Max(0, Math.Min(srcY, image.Height - srcH));

                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(image, ClientRectangle,
                    new RectangleF(srcX, srcY, srcW, srcH), GraphicsUnit.Pixel);

                DrawFeather(g);
            }

            // Covers the left edge with a white-to-transparent gradient so the
            // picture melts into the white background instead of ending in a straight line.
            private void DrawFeather(Graphics g)
            {
                float w = Math.Min(FeatherWidth, Width);
                if (w <= 0) return;

                // 1px extra on the left so no thin line shows at the very edge
                var rect = new RectangleF(-1, 0, w + 1, Height);
                using var brush = new LinearGradientBrush(
                    rect, Color.White, Color.FromArgb(0, 255, 255, 255), 0f);

                // smoothstep curve = gentle start and end (looks more natural than a straight ramp)
                const int n = 12;
                var positions = new float[n + 1];
                var factors = new float[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float t = (float)i / n;
                    positions[i] = t;
                    factors[i] = t * t * (3f - 2f * t);
                }
                brush.Blend = new Blend { Positions = positions, Factors = factors };

                g.FillRectangle(brush, rect);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) image?.Dispose();
                base.Dispose(disposing);
            }
        }

        // Text-only menu item:
        //  - black Times New Roman text, no border, no background
        //  - hover = soft black glow around the letters (no box behind the text)
        //  - click makes the text grow ("pop") then shrink, then runs the action
        private class TextButton : Control
        {
            private const float BaseSize = 12f;
            private const float PopSize = 18f;
            private const int Steps = 8;
            private const TextFormatFlags Flags =
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter;

            private readonly System.Windows.Forms.Timer timer =
                new System.Windows.Forms.Timer { Interval = 12 };
            private Action? onFinished;
            private int step;
            private bool growing;
            private bool hovering;

            public TextButton(string text)
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.ResizeRedraw, true);
                SetStyle(ControlStyles.Selectable, false);   // no focus box

                Text = text;
                Font = new Font("Times New Roman", BaseSize);
                ForeColor = Color.Black;
                BackColor = Color.White;
                Size = new Size(260, 40);
                Margin = new Padding(0);          // items sit right next to each other
                Anchor = AnchorStyles.None;       // centered in the layout cell
                TabStop = false;

                timer.Tick += Timer_Tick;
            }

            public void SetAction(Action action) => onFinished = action;

            // Rectangle that the text occupies (used for drawing + hit testing)
            private Rectangle GetTextRect()
            {
                Size s = TextRenderer.MeasureText(Text, Font, Size.Empty, Flags);
                return new Rectangle(
                    (Width - s.Width) / 2,
                    (Height - s.Height) / 2,
                    s.Width, s.Height);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(BackColor);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                // Build the text as a vector outline so we can glow it
                float emSize = Font.SizeInPoints * g.DpiY / 72f;
                using var path = new GraphicsPath();
                using var format = new StringFormat(StringFormatFlags.NoWrap)
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                path.AddString(Text, Font.FontFamily, (int)Font.Style, emSize, ClientRectangle, format);

                if (hovering)
                {
                    // black glow: stacked, soft, wide strokes around the letters (widest first)
                    for (int i = 6; i >= 1; i--)
                    {
                        using var pen = new Pen(Color.FromArgb(22, 0, 0, 0), i * 2)
                        {
                            LineJoin = LineJoin.Round
                        };
                        g.DrawPath(pen, path);
                    }
                }

                using var brush = new SolidBrush(ForeColor);
                g.FillPath(brush, path);
            }

            private void UpdateHover(Point p)
            {
                bool over = Rectangle.Inflate(GetTextRect(), 8, 0).Contains(p);
                if (over != hovering)
                {
                    hovering = over;
                    Cursor = over ? Cursors.Hand : Cursors.Default;
                    Invalidate();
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
                hovering = false;
                Cursor = Cursors.Default;
                Invalidate();
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                if (!hovering || timer.Enabled) return;   // only clicks on the text count
                step = 0;
                growing = true;
                timer.Start();
            }

            private void Timer_Tick(object? sender, EventArgs e)
            {
                step++;
                float t = (float)step / Steps;

                if (growing)
                {
                    SetFontSize(BaseSize + (PopSize - BaseSize) * t);
                    if (step >= Steps) { growing = false; step = 0; }
                }
                else
                {
                    SetFontSize(PopSize - (PopSize - BaseSize) * t);
                    if (step >= Steps)
                    {
                        timer.Stop();
                        SetFontSize(BaseSize);
                        onFinished?.Invoke();
                    }
                }
            }

            private void SetFontSize(float size)
            {
                var old = Font;
                Font = new Font("Times New Roman", size);
                old.Dispose();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) timer.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}