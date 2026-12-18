using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal partial class Program
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    private static void StyleArcadeWindow(Form form)
    {
        if (SystemInformation.HighContrast) return;
        const int useImmersiveDarkMode = 20;
        const int captionColor = 35;
        const int textColor = 36;
        int dark = 1;
        int caption = ColorTranslator.ToWin32(GSide);
        int ink = ColorTranslator.ToWin32(GInk);
        DwmSetWindowAttribute(form.Handle, useImmersiveDarkMode, ref dark, sizeof(int));
        DwmSetWindowAttribute(form.Handle, captionColor, ref caption, sizeof(int));
        DwmSetWindowAttribute(form.Handle, textColor, ref ink, sizeof(int));
    }

    private static ContextMenuStrip ArcadeMenu(string label = null, bool showsCheckmarks = false)
    {
        var menu = new ContextMenuStrip { AccessibleName = label, ShowImageMargin = false, ShowCheckMargin = showsCheckmarks };
        menu.Opening += (_, _) =>
        {
            if (SystemInformation.HighContrast)
            {
                menu.RenderMode = ToolStripRenderMode.System;
                menu.BackColor = SystemColors.Menu;
                menu.ForeColor = SystemColors.MenuText;
                return;
            }
            menu.BackColor = GPanel;
            menu.ForeColor = GInk;
            menu.Renderer = new ArcadeMenuRenderer();
            int dpi = Dpi(menu);
            menu.Padding = new Padding(Px(5, dpi));
            foreach (ToolStripItem item in menu.Items)
            {
                if (item is ToolStripSeparator) continue;
                item.Padding = new Padding(Px(10, dpi), Px(6, dpi), Px(14, dpi), Px(6, dpi));
            }
        };
        return menu;
    }

    private sealed class ArcadeMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => GPanel;
        public override Color MenuBorder => GEdge;
        public override Color ImageMarginGradientBegin => GPanel;
        public override Color ImageMarginGradientMiddle => GPanel;
        public override Color ImageMarginGradientEnd => GPanel;
        public override Color MenuItemSelected => ArcadeHighContrast ? GAccent : Color.FromArgb(56, 45, 70);
        public override Color MenuItemBorder => ArcadeHighContrast ? GAccent : Color.FromArgb(118, 94, 146);
        public override Color SeparatorDark => GEdge;
        public override Color SeparatorLight => GEdge;
    }

    private sealed class ArcadeMenuRenderer : ToolStripProfessionalRenderer
    {
        internal ArcadeMenuRenderer() : base(new ArcadeMenuColors()) { RoundedEdges = false; }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs args)
        {
            if (!args.Item.Selected && !args.Item.Pressed) return;
            int edge = Math.Max(1, Px(1, Dpi(args.ToolStrip)));
            Rectangle box = new Rectangle(edge, 0, Math.Max(1, args.Item.Width - 2 * edge), Math.Max(1, args.Item.Height - 1));
            using var brush = new SolidBrush(ColorTable.MenuItemSelected);
            using var pen = new Pen(ColorTable.MenuItemBorder);
            args.Graphics.FillRectangle(brush, box);
            args.Graphics.DrawRectangle(pen, box);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs args)
        {
            args.TextColor = !args.Item.Enabled ? GFog :
                ArcadeHighContrast && (args.Item.Selected || args.Item.Pressed) ? GBack : GInk;
            base.OnRenderItemText(args);
        }
    }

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
            Color surface = Enabled ? BackColor : GPanel;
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

    private sealed class LibraryComboBox : ComboBox
    {
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (SystemInformation.HighContrast || !IsHandleCreated || IsDisposed) return;
            if (message.Msg == 0x000F)
            {
                using var graphics = Graphics.FromHwnd(Handle);
                PaintSelection(graphics);
            }
            else if ((message.Msg == 0x0318 || message.Msg == 0x0317) && message.WParam != IntPtr.Zero)
            {
                using var graphics = Graphics.FromHdc(message.WParam);
                PaintSelection(graphics);
            }
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        private void PaintSelection(Graphics graphics)
        {
            if (Width < 4 || Height < 4) return;
            int dpi = Dpi(this);
            using (var background = new SolidBrush(Parent?.BackColor ?? GBack))
                graphics.FillRectangle(background, ClientRectangle);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int radius = Math.Min(Px(7, dpi), (Height - 2) / 2);
            var borderBounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using GraphicsPath outline = RoundRect(borderBounds, radius);
            using (var fill = new SolidBrush(GPanel))
                graphics.FillPath(fill, outline);
            using (var border = new Pen(Focused ? GAccent : GEdge))
                graphics.DrawPath(border, outline);
            int inset = Px(8, dpi);
            int arrowSize = Px(15, dpi);
            var arrow = new Rectangle(Width - inset - arrowSize, (Height - arrowSize) / 2, arrowSize, arrowSize);
            Color ink = Enabled ? GInk : GFog;
            ArcadeIcons.Draw(graphics, "chevron", arrow, ink);
            var textBounds = Rectangle.FromLTRB(inset, 0, Math.Max(inset, arrow.Left - Px(3, dpi)), Height);
            TextRenderer.DrawText(graphics, Text, Font, textBounds, ink, TextFormatFlags.SingleLine |
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused) DrawArcadeFocus(graphics, borderBounds, dpi);
        }
    }

    private sealed class LibrarySearchBox : TextBox
    {
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg != 0x000F && message.Msg != 0x0318 && message.Msg != 0x0317) return;
            if (!IsHandleCreated || IsDisposed || Focused || TextLength != 0) return;
            if (message.Msg == 0x000F)
            {
                using var graphics = Graphics.FromHwnd(Handle);
                PaintHint(graphics);
            }
            else if ((message.Msg == 0x0318 || message.Msg == 0x0317) && message.WParam != IntPtr.Zero)
            {
                using var graphics = Graphics.FromHdc(message.WParam);
                PaintHint(graphics);
            }
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        private void PaintHint(Graphics graphics) => TextRenderer.DrawText(graphics, "Buscar juego o plataforma…",
            Font, ClientRectangle, GFog, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private sealed class LibrarySearchSurface : Panel
    {
        private readonly TextBox input;
        private readonly Button clear;

        internal LibrarySearchSurface(TextBox input, Button clear)
        {
            this.input = input;
            this.clear = clear;
            DoubleBuffered = true;
            BackColor = GPanel;
            Controls.Add(input);
            Controls.Add(clear);
            input.GotFocus += (_, _) => Invalidate();
            input.LostFocus += (_, _) => Invalidate();
            clear.VisibleChanged += (_, _) => PerformLayout();
            MouseDown += (_, _) => input.Focus();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int dpi = Dpi(this);
            int inset = Px(30, dpi);
            int clearWidth = Px(26, dpi);
            int edge = Px(4, dpi);
            int inputHeight = input.PreferredHeight;
            clear.SetBounds(Math.Max(inset, Width - edge - clearWidth), edge, clearWidth, Math.Max(1, Height - edge * 2));
            int right = clear.Visible ? clear.Left : Width - Px(8, dpi);
            input.SetBounds(inset, (Height - inputHeight) / 2, Math.Max(1, right - inset), inputHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.Clear(Parent?.BackColor ?? GBack);
            if (Width < 4 || Height < 4) return;
            int dpi = Dpi(this);
            int radius = Math.Min(Px(7, dpi), (Height - 2) / 2);
            using GraphicsPath outline = RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), radius);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(GPanel)) e.Graphics.FillPath(fill, outline);
            using (var border = new Pen(input.Focused ? GAccent : GEdge)) e.Graphics.DrawPath(border, outline);
            int size = Px(15, dpi);
            ArcadeIcons.Draw(e.Graphics, "search", new Rectangle(Px(8, dpi), (Height - size) / 2, size, size), GFog);
        }
    }

    private sealed class LibraryRail : FlowLayoutPanel
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr context);

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            bool print = message.Msg == 0x0317;
            bool nativePaint = message.Msg == 0x0085 || message.Msg == 0x0115 || message.Msg == 0x020A;
            if ((!print && !nativePaint) || !IsHandleCreated || IsDisposed || ArcadeHighContrast ||
                !VerticalScroll.Visible || Width <= ClientSize.Width) return;

            IntPtr context = print ? message.WParam : GetWindowDC(Handle);
            if (context == IntPtr.Zero) return;
            try
            {
                using var graphics = Graphics.FromHdc(context);
                PaintScrollRail(graphics);
            }
            finally
            {
                if (!print) ReleaseDC(Handle, context);
            }
        }

        private void PaintScrollRail(Graphics graphics) => PaintNativeScrollBar(graphics, this,
            new Rectangle(ClientSize.Width, 0, Width - ClientSize.Width, ClientSize.Height), -5);
    }

    private sealed class LibraryScrollBar : VScrollBar
    {
        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            bool print = message.Msg == 0x0317 || message.Msg == 0x0318;
            if ((!print && message.Msg != 0x000F) || !IsHandleCreated || IsDisposed || ArcadeHighContrast) return;
            if (print && message.WParam == IntPtr.Zero) return;
            using var graphics = print ? Graphics.FromHdc(message.WParam) : Graphics.FromHwnd(Handle);
            PaintNativeScrollBar(graphics, this, ClientRectangle, -4);
        }
    }

    // GetScrollBarInfo keeps the painted thumb aligned with Windows' native drag target.
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeScrollBarInfo
    {
        internal int Size;
        internal int Left, Top, Right, Bottom;
        internal int ButtonSize, ThumbTop, ThumbBottom, Reserved;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
        internal uint[] State;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetScrollBarInfo(IntPtr window, int objectId, ref NativeScrollBarInfo info);

    private static void PaintNativeScrollBar(Graphics graphics, Control control, Rectangle track, int objectId)
    {
        var info = new NativeScrollBarInfo { Size = Marshal.SizeOf<NativeScrollBarInfo>(), State = new uint[6] };
        if (track.Width <= 0 || track.Height <= 0 || !GetScrollBarInfo(control.Handle, objectId, ref info)) return;
        using (var background = new SolidBrush(control.Parent?.BackColor ?? GBack))
            graphics.FillRectangle(background, track);

        int dpi = Dpi(control);
        int inset = Math.Min(track.Width / 2, Px(3, dpi));
        int width = Math.Max(1, track.Width - 2 * inset);
        int top = Math.Max(0, Math.Min(track.Height, info.ThumbTop));
        int bottom = Math.Max(top, Math.Min(track.Height, info.ThumbBottom));
        int radius = Math.Min(width, bottom - top) / 2;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (radius > 0)
        {
            using var thumb = new SolidBrush(Color.FromArgb(99, 90, 116));
            using GraphicsPath outline = RoundRect(new Rectangle(track.Left + inset, track.Top + top, width, bottom - top), radius);
            graphics.FillPath(thumb, outline);
        }
        int arrowSize = Math.Min(Px(12, dpi), Math.Min(track.Width, info.ButtonSize));
        if (arrowSize <= 0) return;
        int x = track.Left + (track.Width - arrowSize) / 2;
        int margin = (info.ButtonSize - arrowSize) / 2;
        ArcadeIcons.Draw(graphics, "chevron-up", new Rectangle(x, track.Top + margin, arrowSize, arrowSize), GFog);
        ArcadeIcons.Draw(graphics, "chevron", new Rectangle(x, track.Bottom - info.ButtonSize + margin, arrowSize, arrowSize), GFog);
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
