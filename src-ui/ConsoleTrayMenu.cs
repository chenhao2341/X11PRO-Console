using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace X11App
{
    internal sealed class ConsoleTrayMenu : ContextMenuStrip
    {
        private const string EmergencyHotkey = "Ctrl + Shift + F12";
        private const uint MonitorDefaultToNearest = 2;
        private const TextFormatFlags MeasureFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        private const TextFormatFlags SingleLine = MeasureFlags | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

        private readonly string displayName;
        private readonly Bitmap brandImage;
        private readonly Font rowFont = new Font("Microsoft YaHei UI", 9.5F);
        private readonly Font titleFont = new Font("Microsoft YaHei UI", 10.25F, FontStyle.Bold);
        private readonly Font statusFont = new Font("Microsoft YaHei UI", 8.25F);
        private readonly MenuHeader header;
        private readonly MenuAction pauseAction;
        private readonly MenuAction emergencyAction;
        private readonly ToolStripRenderer paletteRenderer;
        private readonly ToolStripRenderer systemRenderer = new ToolStripSystemRenderer();

        private MenuPalette palette = MenuPalette.Black;
        private int scalePercent = 100;
        private bool systemContrast;
        private string deviceStatus = "等待连接";
        private string mappingStatus = "映射已暂停";
        private bool deviceConnected;

        internal ConsoleTrayMenu(string displayName, Icon brand, Action open, Action toggle, Action stop, Action exit)
        {
            this.displayName = displayName;
            brandImage = brand == null ? null : brand.ToBitmap();
            paletteRenderer = new MenuRenderer(this);

            Name = "X11PROTrayMenu";
            AccessibleName = displayName + " 托盘菜单";
            Font = rowFont;
            ShowImageMargin = false;
            ShowCheckMargin = false;
            DropShadowEnabled = true;
            Renderer = paletteRenderer;

            header = new MenuHeader(this);
            var openAction = new MenuAction(this, "打开控制台", Glyph.Window, open);
            pauseAction = new MenuAction(this, "启用映射", Glyph.Play, toggle);
            emergencyAction = new MenuAction(this, "紧急停止并暂停映射", Glyph.Stop, stop);
            var exitAction = new MenuAction(this, "退出 " + displayName, Glyph.Exit, exit);
            Items.AddRange(new ToolStripItem[] {
                header, new ToolStripSeparator(), openAction, pauseAction,
                emergencyAction, new ToolStripSeparator(), exitAction
            });
            UpdateLayoutMetrics();
            UpdateHeaderText();
        }

        internal void SetAppearance(string value)
        {
            switch (value)
            {
                case "black": palette = MenuPalette.Black; break;
                case "graphite": palette = MenuPalette.Graphite; break;
                case "light": palette = MenuPalette.Light; break;
                default: return;
            }
            Invalidate();
        }

        internal void SetPaused(bool paused)
        {
            pauseAction.Text = paused ? "启用映射" : "暂停映射";
            pauseAction.IconGlyph = paused ? Glyph.Play : Glyph.Pause;
        }

        internal void SetStatus(string connection, bool connected, bool ready, bool paused, string hotkeyText)
        {
            deviceStatus = String.IsNullOrEmpty(connection) ? "等待连接" : connection;
            deviceConnected = connected;
            mappingStatus = !ready ? "映射未就绪" : (paused ? "映射已暂停" : "映射已启用");
            SetPaused(paused);
            bool hasHotkey = hotkeyText == EmergencyHotkey;
            emergencyAction.ShortcutKeyDisplayString = hasHotkey ? EmergencyHotkey.Replace(" ", "") : "";
            emergencyAction.AccessibleDescription = hasHotkey ? EmergencyHotkey : "";
            UpdateHeaderText();
        }

        protected override void OnOpening(CancelEventArgs e)
        {
            systemContrast = SystemInformation.HighContrast;
            Renderer = systemContrast ? systemRenderer : paletteRenderer;
            scalePercent = GetPopupScale();
            UpdateLayoutMetrics();
            UpdateShape();
            base.OnOpening(e);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (header != null) UpdateShape();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing) return;
            if (brandImage != null) brandImage.Dispose();
            rowFont.Dispose();
            titleFont.Dispose();
            statusFont.Dispose();
        }

        private void UpdateHeaderText()
        {
            header.Text = displayName + " · " + deviceStatus + " · " + mappingStatus;
        }

        private void UpdateLayoutMetrics()
        {
            SuspendLayout();
            Padding = new Padding(ScalePixels(6));
            foreach (ToolStripItem item in Items)
            {
                item.AutoSize = false;
                item.Margin = Padding.Empty;
                int height = item == header ? 56 : (item is ToolStripSeparator ? 10 : 34);
                item.Size = new Size(ScalePixels(310), ScalePixels(height));
            }
            ResumeLayout(true);
        }

        private int ScalePixels(int size)
        {
            return (size * scalePercent + 50) / 100;
        }

        private int GetPopupScale()
        {
            try
            {
                int scale;
                IntPtr monitor = MonitorFromPoint(Cursor.Position, MonitorDefaultToNearest);
                if (monitor != IntPtr.Zero && GetScaleFactorForMonitor(monitor, out scale) == 0 && scale >= 100)
                    return scale;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return Math.Max(100, DeviceDpi * 100 / 96);
        }

        private void UpdateShape()
        {
            if (Width < 2 || Height < 2) return;
            Region previous = Region;
            if (systemContrast) Region = null;
            else
            {
                using (GraphicsPath path = Rounded(new RectangleF(0, 0, Width, Height), ScalePixels(11)))
                    Region = new Region(path);
            }
            if (previous != null) previous.Dispose();
        }

        private void PaintHeader(Graphics graphics, Size size)
        {
            Color primary = systemContrast ? SystemColors.MenuText : palette.Text;
            Color muted = systemContrast ? SystemColors.MenuText : palette.Muted;
            if (brandImage != null)
                graphics.DrawImage(brandImage, new Rectangle(ScalePixels(11), ScalePixels(12), ScalePixels(30), ScalePixels(30)));

            int left = ScalePixels(52);
            int right = size.Width - ScalePixels(10);
            TextRenderer.DrawText(graphics, displayName, titleFont, new Rectangle(left, ScalePixels(7), right - left, ScalePixels(22)), primary, SingleLine);

            using (var brush = new SolidBrush(systemContrast ? primary : (deviceConnected ? palette.Online : palette.Muted)))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.FillEllipse(brush, left, ScalePixels(36), ScalePixels(5), ScalePixels(5));
                graphics.SmoothingMode = SmoothingMode.Default;
            }

            int statusStart = left + ScalePixels(10);
            string mapping = " · " + mappingStatus;
            int mappingWidth = MeasureLine(graphics, mapping, statusFont);
            int deviceWidth = Math.Min(right - statusStart - mappingWidth,
                MeasureLine(graphics, deviceStatus, statusFont) + ScalePixels(3));
            TextRenderer.DrawText(graphics, deviceStatus, statusFont, new Rectangle(statusStart, ScalePixels(29), Math.Max(0, deviceWidth), ScalePixels(19)), muted, SingleLine);
            TextRenderer.DrawText(graphics, mapping, statusFont, new Rectangle(statusStart + Math.Max(0, deviceWidth), ScalePixels(29), mappingWidth, ScalePixels(19)), muted, SingleLine);
        }

        private void PaintAction(Graphics graphics, MenuAction action)
        {
            bool danger = action.IconGlyph == Glyph.Stop;
            Color text = danger ? palette.Danger : palette.Text;
            if (!action.Enabled) text = palette.Muted;
            if (action.Selected || action.Pressed)
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(danger ? palette.DangerHover : palette.Hover))
                using (GraphicsPath path = Rounded(new RectangleF(1, 1, action.Width - 2, action.Height - 2), ScalePixels(6)))
                    graphics.FillPath(brush, path);
                graphics.SmoothingMode = SmoothingMode.Default;
            }

            Color glyph = danger ? palette.Danger : (action.IconGlyph == Glyph.Window ? palette.Accent : palette.Muted);
            DrawGlyph(graphics, action.IconGlyph, glyph, ScalePixels(11), (action.Height - ScalePixels(16)) / 2);
            int left = ScalePixels(37);
            int right = action.Width - ScalePixels(12);
            string shortcut = action.ShortcutKeyDisplayString;
            if (!String.IsNullOrEmpty(shortcut))
            {
                int hintWidth = MeasureLine(graphics, shortcut, statusFont);
                TextRenderer.DrawText(graphics, shortcut, statusFont,
                    new Rectangle(right - hintWidth, 0, hintWidth, action.Height), palette.Muted, SingleLine | TextFormatFlags.Right);
                right -= hintWidth + ScalePixels(10);
            }
            TextRenderer.DrawText(graphics, action.Text, rowFont,
                new Rectangle(left, 0, Math.Max(0, right - left), action.Height), text, SingleLine);
        }

        private static int MeasureLine(Graphics graphics, string text, Font font)
        {
            return TextRenderer.MeasureText(graphics, text, font, new Size(Int32.MaxValue, Int32.MaxValue), MeasureFlags).Width + 2;
        }

        private void DrawGlyph(Graphics graphics, Glyph glyph, Color color, int left, int top)
        {
            GraphicsState saved = graphics.Save();
            graphics.TranslateTransform(left, top);
            float scale = ScalePixels(16) / 16F;
            graphics.ScaleTransform(scale, scale);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(color, 1.35F) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                switch (glyph)
                {
                    case Glyph.Window:
                        using (GraphicsPath path = Rounded(new RectangleF(1.6F, 3.15F, 12.8F, 9.7F), 1.65F))
                            graphics.DrawPath(pen, path);
                        graphics.DrawLine(pen, 2, 6.1F, 14, 6.1F);
                        break;
                    case Glyph.Play:
                        graphics.DrawPolygon(pen, new[] { new PointF(5, 3), new PointF(12.5F, 8), new PointF(5, 13) });
                        break;
                    case Glyph.Pause:
                        graphics.DrawLine(pen, 5.5F, 3.8F, 5.5F, 12.2F);
                        graphics.DrawLine(pen, 10.5F, 3.8F, 10.5F, 12.2F);
                        break;
                    case Glyph.Stop:
                        using (GraphicsPath path = Rounded(new RectangleF(3, 3, 10, 10), 1.8F))
                            graphics.DrawPath(pen, path);
                        break;
                    case Glyph.Exit:
                        graphics.DrawLines(pen, new[] { new PointF(7, 2.5F), new PointF(2.5F, 2.5F),
                            new PointF(2.5F, 13.5F), new PointF(7, 13.5F) });
                        graphics.DrawLine(pen, 6, 8, 13.7F, 8);
                        graphics.DrawLines(pen, new[] { new PointF(10.5F, 4.8F), new PointF(13.7F, 8),
                            new PointF(10.5F, 11.2F) });
                        break;
                }
            }
            graphics.Restore(saved);
        }

        private static GraphicsPath Rounded(RectangleF bounds, float radius)
        {
            float diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            var path = new GraphicsPath();
            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(Point point, uint flags);

        [DllImport("shcore.dll")]
        private static extern int GetScaleFactorForMonitor(IntPtr monitor, out int scale);

        private enum Glyph { Window, Play, Pause, Stop, Exit }

        private sealed class MenuHeader : ToolStripLabel
        {
            private readonly ConsoleTrayMenu menu;
            public MenuHeader(ConsoleTrayMenu menu)
            {
                this.menu = menu;
                AccessibleRole = AccessibleRole.StaticText;
            }
            protected override void OnPaint(PaintEventArgs e) { menu.PaintHeader(e.Graphics, Size); }
        }

        private sealed class MenuAction : ToolStripMenuItem
        {
            private readonly ConsoleTrayMenu menu;
            public Glyph IconGlyph;
            public MenuAction(ConsoleTrayMenu menu, string text, Glyph glyph, Action command) : base(text)
            {
                this.menu = menu;
                IconGlyph = glyph;
                Click += delegate { command(); };
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                if (menu.systemContrast) base.OnPaint(e);
                else menu.PaintAction(e.Graphics, this);
            }
        }

        private sealed class MenuRenderer : ToolStripProfessionalRenderer
        {
            private readonly ConsoleTrayMenu menu;
            public MenuRenderer(ConsoleTrayMenu menu) { this.menu = menu; RoundedEdges = false; }
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                e.Graphics.Clear(menu.palette.Surface);
            }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(menu.palette.Border))
                using (GraphicsPath path = Rounded(new RectangleF(.5F, .5F, menu.Width - 1, menu.Height - 1), menu.ScalePixels(11)))
                    e.Graphics.DrawPath(pen, path);
            }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                using (var pen = new Pen(menu.palette.Border))
                    e.Graphics.DrawLine(pen, menu.ScalePixels(10), e.Item.Height / 2, e.Item.Width - menu.ScalePixels(10), e.Item.Height / 2);
            }
        }

        private sealed class MenuPalette
        {
            internal readonly Color Surface, Border, Text, Muted, Hover, Accent, Online, Danger, DangerHover;

            internal static readonly MenuPalette Black = new MenuPalette(0x171D25, 0x344050, 0xF1F5F9, 0xA6B5C8,
                0x253342, 0x8AD4FF, 0x34D399, 0xFDA4A4, 0x3B252B);
            internal static readonly MenuPalette Graphite = new MenuPalette(0x1A241F, 0x364B42, 0xEDF2EF, 0xA5B9AF,
                0x2A3B33, 0x80EAD0, 0x6EE7B7, 0xFDA4A4, 0x3D2B2D);
            internal static readonly MenuPalette Light = new MenuPalette(0xFBFCFE, 0xCFD8E4, 0x111827, 0x526477,
                0xE8F0F8, 0x0369A1, 0x0F766E, 0xB91C1C, 0xFDE8E9);

            private MenuPalette(int surface, int border, int text, int muted, int hover, int accent, int online, int danger, int dangerHover)
            {
                Surface = Rgb(surface);
                Border = Rgb(border);
                Text = Rgb(text);
                Muted = Rgb(muted);
                Hover = Rgb(hover);
                Accent = Rgb(accent);
                Online = Rgb(online);
                Danger = Rgb(danger);
                DangerHover = Rgb(dangerHover);
            }

            private static Color Rgb(int value) { return Color.FromArgb(unchecked((int)0xFF000000) | value); }
        }
    }
}
