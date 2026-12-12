using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal partial class Program
{
    private sealed class InterfaceButton : Button
    {
        private bool hovered;
        private bool pressed;
        private string iconKey;
        internal string IconKey
        {
            get => iconKey;
            set
            {
                if (iconKey == value) return;
                iconKey = value;
                Invalidate();
            }
        }
        internal bool IconOnly { get; set; }
        internal bool AlignIconLeft { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            Color parentColor = Parent?.BackColor ?? GBack;
            graphics.Clear(parentColor);
            if (Width < 4 || Height < 4) return;

            int dpi = Dpi(this);
            int radius = Math.Min(Px(9, dpi), (Math.Min(Width, Height) - 2) / 2);
            var borderBounds = new Rectangle(0, 0, Width - 1, Height - 1);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath path = RoundRect(borderBounds, radius);
            Color surface = BackColor;
            if (Enabled && !ArcadeHighContrast && (pressed || hovered))
                surface = MixButtonColors(surface, pressed ? parentColor : ForeColor, pressed ? 0.18 : 0.10);
            using (var fill = new SolidBrush(surface))
                graphics.FillPath(fill, path);
            if (FlatAppearance.BorderSize > 0)
            {
                using var border = new Pen(FlatAppearance.BorderColor);
                graphics.DrawPath(border, path);
            }

            Color ink = Enabled ? ForeColor : GFog;
            int edge = Math.Min(Px(11, dpi), Math.Max(0, (Width - 1) / 4));
            var content = new Rectangle(edge, 0, Width - edge * 2, Height);
            int iconSize = Math.Min(Px(16, dpi), Math.Min(content.Width, Height - Px(6, dpi)));
            bool canDrawIcon = !String.IsNullOrEmpty(IconKey) && iconSize > 0;
            bool onlyIcon = IconOnly || canDrawIcon && content.Width < Px(40, dpi);
            int gap = Px(8, dpi);
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (canDrawIcon)
            {
                int textWidth = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
                int packed = Math.Min(content.Width, iconSize + gap + textWidth + Px(7, dpi));
                int x = onlyIcon ? content.Left + (content.Width - iconSize) / 2 :
                    AlignIconLeft ? content.Left : content.Left + (content.Width - packed) / 2;
                if (ArcadeIcons.Draw(graphics, IconKey, new Rectangle(x, (Height - iconSize) / 2, iconSize, iconSize), ink))
                {
                    if (!onlyIcon)
                    {
                        int textLeft = x + iconSize + gap;
                        TextRenderer.DrawText(graphics, Text, Font,
                            Rectangle.FromLTRB(textLeft, content.Top, content.Right, content.Bottom), ink, flags);
                    }
                }
                else TextRenderer.DrawText(graphics, Text, Font, content, ink, flags | TextFormatFlags.HorizontalCenter);
            }
            else TextRenderer.DrawText(graphics, Text, Font, content, ink, flags | TextFormatFlags.HorizontalCenter);

            if (Focused) DrawArcadeFocus(graphics, borderBounds, dpi);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed = e.Button == MouseButtons.Left; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) pressed = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        private static Color MixButtonColors(Color from, Color to, double amount) => Color.FromArgb(
            (int)(from.R + (to.R - from.R) * amount),
            (int)(from.G + (to.G - from.G) * amount),
            (int)(from.B + (to.B - from.B) * amount));
    }

    private sealed class GameDetailsSurface : TableLayoutPanel
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? GBack);
            if (Width < 4 || Height < 4) return;
            int radius = Math.Min(Px(13, Dpi(this)), (Math.Min(Width, Height) - 2) / 2);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath outline = RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), radius);
            using var brush = new SolidBrush(BackColor);
            using var border = new Pen(GEdge);
            e.Graphics.FillPath(brush, outline);
            e.Graphics.DrawPath(border, outline);
        }
    }
}
