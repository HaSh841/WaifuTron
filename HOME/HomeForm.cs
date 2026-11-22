using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WaifuTron.HOME
{
  
    public class HomeForm : Form
    {
        public HomeForm()
        {
      
            Text = "WaifuTron - Home";
            ClientSize = new Size(1280, 720);
            MinimumSize = new Size(960, 540);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;

            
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
           
            MessageBox.Show("Start clicked!");
        }

        private void MenuAction()
        {
            
            MessageBox.Show("Menu clicked!");
        }

        
        private class TextButton : Control
        {
            private const float BaseSize = 12f;
            private const float PopSize = 20f;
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
                SetStyle(ControlStyles.Selectable, false);  

                Text = text;
                Font = new Font("Times New Roman", BaseSize);
                ForeColor = Color.Black;
                BackColor = Color.White;
                Size = new Size(260, 48);
                Margin = new Padding(0);         
                Anchor = AnchorStyles.None;       
                TabStop = false;

                timer.Tick += Timer_Tick;
            }

            public void SetAction(Action action) => onFinished = action;

           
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
                if (!hovering || timer.Enabled) return;  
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