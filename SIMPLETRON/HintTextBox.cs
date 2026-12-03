using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace WaifuTron.SIMPLETRON
{
    // A text box that can show a faint "hint" while it is empty and not being used.
    // The hint is only painted on top, it is never real text: as soon as you click into the box
    // it disappears, and it comes back if you leave the box while it is still empty.
    // (The built-in PlaceholderText doesn't work on multi-line boxes, so this draws it itself.)
    internal sealed class HintTextBox : TextBox
    {
        private const int WM_PAINT = 0x000F;

        // ================== SETTINGS YOU CAN TWEAK ==================
        // Where the hint starts inside the box (pixels). Raise/lower these if it doesn't line up
        // exactly with where your own typing starts.
        private const int HintOffsetX = 1;
        private const int HintOffsetY = 0;
        // =============================================================

        private string hint = "";
        private Color hintColor = Color.FromArgb(160, 160, 160);   // faint gray

        // Set from code only, so the Visual Studio designer should neither show nor save them
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Hint
        {
            get => hint;
            set { hint = value ?? ""; Invalidate(); }
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color HintColor
        {
            get => hintColor;
            set { hintColor = value; Invalidate(); }
        }

        private bool ShowHint => hint.Length > 0 && TextLength == 0 && !Focused;

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            // after the box has painted itself, lay the hint over the empty box
            if (m.Msg == WM_PAINT && ShowHint)
            {
                using Graphics g = CreateGraphics();
                Rectangle r = new Rectangle(HintOffsetX, HintOffsetY,
                    Math.Max(1, ClientSize.Width - HintOffsetX),
                    Math.Max(1, ClientSize.Height - HintOffsetY));
                TextRenderer.DrawText(g, hint, Font, r, hintColor, BackColor,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding |
                    TextFormatFlags.NoPrefix);
            }
        }

        // repaint whenever the hint should appear or disappear
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
    }
}