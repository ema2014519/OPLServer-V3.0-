using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OPLServer
{
    public static class Ps2SlimColors
    {
        public static readonly Color ChassisMatte = Color.FromArgb(20, 22, 27);
        public static readonly Color ChassisBorder = Color.FromArgb(46, 51, 62);
        public static readonly Color GlossyStrip = Color.FromArgb(9, 10, 13);
        public static readonly Color GlossyHighlight = Color.FromArgb(44, 48, 60);
        public static readonly Color Ps2Blue = Color.FromArgb(0, 112, 209);
        public static readonly Color Ps2Cyan = Color.FromArgb(0, 168, 232);
        public static readonly Color PanelDark = Color.FromArgb(27, 30, 37);
        public static readonly Color CardBg = Color.FromArgb(25, 28, 35);
        public static readonly Color InputBg = Color.FromArgb(14, 16, 21);
        public static readonly Color ConsoleBg = Color.FromArgb(12, 14, 18);
        public static readonly Color ConsoleAltRow = Color.FromArgb(16, 19, 25);
        public static readonly Color ConsoleHeader = Color.FromArgb(23, 26, 33);
        public static readonly Color TextPrimary = Color.FromArgb(236, 239, 245);
        public static readonly Color TextMuted = Color.FromArgb(148, 156, 170);
        public static readonly Color LedGreen = Color.FromArgb(34, 197, 94);
        public static readonly Color LedRed = Color.FromArgb(239, 68, 68);
        public static readonly Color WarnAmber = Color.FromArgb(251, 191, 36);
        public static readonly Color ErrorRed = Color.FromArgb(248, 113, 113);
        public static readonly Color CloseHover = Color.FromArgb(220, 38, 38);
    }

    public class ModernButton : Button
    {
        private bool isHovered = false;
        private bool isPressed = false;
        public int CornerRadius { get; set; } = 6;
        public Color AccentColor { get; set; } = Ps2SlimColors.Ps2Blue;
        public bool IsActive { get; set; } = false;
        public Color HoverBackColor { get; set; } = Color.FromArgb(42, 47, 58);

        public ModernButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Ps2SlimColors.PanelDark;
            ForeColor = Ps2SlimColors.TextPrimary;
            Font = new Font("Segoe UI", 8.75f, FontStyle.Regular);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            isHovered = false;
            isPressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            isPressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            isPressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Ps2SlimColors.ChassisMatte);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = BackColor;
            if (!Enabled)
            {
                fill = Color.FromArgb(22, 24, 29);
            }
            else if (IsActive)
            {
                fill = isHovered ? ControlPaint.Light(AccentColor, 0.12f) : Color.FromArgb(30, AccentColor.R, AccentColor.G, AccentColor.B);
                if (BackColor == AccentColor) fill = isHovered ? ControlPaint.Light(AccentColor, 0.1f) : AccentColor;
            }
            else if (isPressed)
            {
                fill = Ps2SlimColors.GlossyStrip;
            }
            else if (isHovered)
            {
                fill = HoverBackColor;
            }

            Color border = IsActive ? AccentColor : (isHovered ? Color.FromArgb(72, 80, 96) : Ps2SlimColors.ChassisBorder);

            using (GraphicsPath path = Ps2SlimGraphics.CreateRoundedRectPath(rect, CornerRadius))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            Color textCol = Enabled ? (IsActive ? Color.White : ForeColor) : Ps2SlimColors.TextMuted;
            TextRenderer.DrawText(
                g,
                Text,
                Font,
                ClientRectangle,
                textCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    public class ModernTabButton : Button
    {
        private bool isHovered = false;
        public bool IsSelected { get; set; } = false;

        public ModernTabButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseMnemonic = false;
            BackColor = Ps2SlimColors.ChassisMatte;
            ForeColor = Ps2SlimColors.TextMuted;
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            isHovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            isHovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color bg = IsSelected
                ? Ps2SlimColors.PanelDark
                : (isHovered ? Color.FromArgb(26, 29, 36) : Ps2SlimColors.ChassisMatte);

            using (SolidBrush brush = new SolidBrush(bg))
            {
                g.FillRectangle(brush, ClientRectangle);
            }

            if (IsSelected)
            {
                using (SolidBrush accent = new SolidBrush(Ps2SlimColors.Ps2Cyan))
                {
                    g.FillRectangle(accent, 0, Height - 3, Width, 3);
                }
            }

            Font fontToUse = IsSelected ? new Font(Font, FontStyle.Bold) : Font;
            Color textCol = IsSelected ? Ps2SlimColors.TextPrimary : (isHovered ? Ps2SlimColors.TextPrimary : Ps2SlimColors.TextMuted);
            TextRenderer.DrawText(
                g,
                Text,
                fontToUse,
                ClientRectangle,
                textCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (IsSelected) fontToUse.Dispose();
        }
    }

    public class Ps2SlimColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Ps2SlimColors.PanelDark; } }
        public override Color ImageMarginGradientBegin { get { return Ps2SlimColors.PanelDark; } }
        public override Color ImageMarginGradientMiddle { get { return Ps2SlimColors.PanelDark; } }
        public override Color ImageMarginGradientEnd { get { return Ps2SlimColors.PanelDark; } }
        public override Color MenuBorder { get { return Ps2SlimColors.ChassisBorder; } }
        public override Color MenuItemBorder { get { return Ps2SlimColors.Ps2Blue; } }
        public override Color MenuItemSelected { get { return Color.FromArgb(42, 48, 60); } }
        public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(42, 48, 60); } }
        public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(42, 48, 60); } }
        public override Color MenuItemPressedGradientBegin { get { return Ps2SlimColors.GlossyStrip; } }
        public override Color MenuItemPressedGradientEnd { get { return Ps2SlimColors.GlossyStrip; } }
        public override Color ToolStripBorder { get { return Ps2SlimColors.ChassisBorder; } }
        public override Color ToolStripGradientBegin { get { return Ps2SlimColors.PanelDark; } }
        public override Color ToolStripGradientMiddle { get { return Ps2SlimColors.PanelDark; } }
        public override Color ToolStripGradientEnd { get { return Ps2SlimColors.PanelDark; } }
        public override Color SeparatorDark { get { return Ps2SlimColors.ChassisBorder; } }
        public override Color SeparatorLight { get { return Ps2SlimColors.GlossyStrip; } }
    }

    public class Ps2SlimToolStripRenderer : ToolStripProfessionalRenderer
    {
        public Ps2SlimToolStripRenderer() : base(new Ps2SlimColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Ps2SlimColors.TextPrimary : Ps2SlimColors.TextMuted;
            base.OnRenderItemText(e);
        }
    }

    public static class Ps2SlimGraphics
    {
        public static GraphicsPath CreateRoundedRectPath(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void ApplyRoundedRegion(Form form, int radius)
        {
            if (form.Width <= 0 || form.Height <= 0) return;
            Rectangle rect = new Rectangle(0, 0, form.Width, form.Height);
            using (GraphicsPath path = CreateRoundedRectPath(rect, radius))
            {
                Region oldRegion = form.Region;
                form.Region = new Region(path);
                if (oldRegion != null) oldRegion.Dispose();
            }
        }

        public static void PaintConsoleHeader(Graphics g, Rectangle bounds, bool serverRunning)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush bg = new SolidBrush(Ps2SlimColors.ChassisMatte))
            {
                g.FillRectangle(bg, bounds);
            }

            int stripTop = 44;
            int stripHeight = 22;
            Rectangle glossyRect = new Rectangle(0, stripTop, bounds.Width, stripHeight);
            using (SolidBrush glossy = new SolidBrush(Ps2SlimColors.GlossyStrip))
            {
                g.FillRectangle(glossy, glossyRect);
            }
            using (Pen hi = new Pen(Ps2SlimColors.GlossyHighlight))
            {
                g.DrawLine(hi, 0, stripTop, bounds.Width, stripTop);
            }

            using (Pen blueLine = new Pen(Ps2SlimColors.Ps2Blue, 2f))
            {
                g.DrawLine(blueLine, 18, stripTop + stripHeight - 1, 240, stripTop + stripHeight - 1);
            }

            using (Pen groove = new Pen(Color.FromArgb(11, 12, 15), 2f))
            {
                for (int i = 0; i < 4; i++)
                {
                    int y = 12 + (i * 6);
                    g.DrawLine(groove, 18, y, 74, y);
                }
            }

            using (Pen border = new Pen(Ps2SlimColors.ChassisBorder))
            {
                g.DrawLine(border, 0, bounds.Height - 1, bounds.Width, bounds.Height - 1);
            }

            Color ledColor = serverRunning ? Ps2SlimColors.LedGreen : Ps2SlimColors.LedRed;
            Rectangle ledHalo = new Rectangle(bounds.Width - 274, 14, 16, 16);
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(60, ledColor)))
            {
                g.FillEllipse(halo, ledHalo);
            }
            Rectangle ledCore = new Rectangle(bounds.Width - 270, 18, 8, 8);
            using (SolidBrush core = new SolidBrush(ledColor))
            {
                g.FillEllipse(core, ledCore);
            }
        }

        public static void ConfigureDarkListView(ListView listView, bool withSeverityBadges)
        {
            listView.BackColor = Ps2SlimColors.ConsoleBg;
            listView.ForeColor = Ps2SlimColors.TextPrimary;
            listView.BorderStyle = BorderStyle.None;
            listView.FullRowSelect = true;
            listView.GridLines = false;
            listView.OwnerDraw = true;
            listView.Font = new Font("Consolas", 9f, FontStyle.Regular);

            ImageList rowSpacer = new ImageList();
            rowSpacer.ImageSize = new Size(1, 26);
            listView.SmallImageList = rowSpacer;

            listView.DrawColumnHeader += delegate(object sender, DrawListViewColumnHeaderEventArgs e)
            {
                using (SolidBrush bg = new SolidBrush(Ps2SlimColors.ConsoleHeader))
                {
                    e.Graphics.FillRectangle(bg, e.Bounds);
                }
                using (Pen sep = new Pen(Ps2SlimColors.ChassisBorder))
                {
                    e.Graphics.DrawLine(sep, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                }
                using (Font hdrFont = new Font("Segoe UI", 8.5f, FontStyle.Bold))
                {
                    TextRenderer.DrawText(
                        e.Graphics,
                        e.Header.Text,
                        hdrFont,
                        new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height),
                        Ps2SlimColors.TextMuted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                }
            };

            listView.DrawItem += delegate(object sender, DrawListViewItemEventArgs e)
            {
                Color rowBg = e.Item.Selected
                    ? Color.FromArgb(26, 54, 93)
                    : ((e.ItemIndex % 2 == 0) ? Ps2SlimColors.ConsoleBg : Ps2SlimColors.ConsoleAltRow);
                using (SolidBrush bg = new SolidBrush(rowBg))
                {
                    e.Graphics.FillRectangle(bg, e.Bounds);
                }
            };

            listView.DrawSubItem += delegate(object sender, DrawListViewSubItemEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (withSeverityBadges && e.ColumnIndex == 1)
                {
                    string sev = e.SubItem.Text ?? "";
                    Color badgeText = Ps2SlimColors.TextMuted;
                    if (sev.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        sev.IndexOf("Critical", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        badgeText = Ps2SlimColors.ErrorRed;
                    }
                    else if (sev.IndexOf("Warn", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        badgeText = Ps2SlimColors.WarnAmber;
                    }
                    else if (sev.IndexOf("Info", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        badgeText = Ps2SlimColors.Ps2Cyan;
                    }

                    Rectangle pill = new Rectangle(e.Bounds.X + 6, e.Bounds.Y + 4, Math.Max(40, e.Bounds.Width - 14), Math.Max(14, e.Bounds.Height - 8));
                    using (GraphicsPath path = CreateRoundedRectPath(pill, 4))
                    using (SolidBrush pillBg = new SolidBrush(Color.FromArgb(32, badgeText)))
                    {
                        e.Graphics.FillPath(pillBg, path);
                    }
                    TextRenderer.DrawText(
                        e.Graphics,
                        sev.ToUpperInvariant(),
                        new Font("Segoe UI", 7.5f, FontStyle.Bold),
                        pill,
                        badgeText,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    return;
                }

                Color textColor = (e.ColumnIndex == 0 || e.ColumnIndex == 2)
                    ? Ps2SlimColors.TextMuted
                    : Ps2SlimColors.TextPrimary;

                TextRenderer.DrawText(
                    e.Graphics,
                    e.SubItem.Text,
                    listView.Font,
                    new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height),
                    textColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
        }
    }
}
