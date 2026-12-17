using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Grabber
{
    /// <summary>Colors, fonts, DPI scaling and a few Windows tricks (dark title bar, dark scrollbars).</summary>
    static class Theme
    {
        // ---- palette (dark) ----
        public static readonly Color Bg = Color.FromArgb(14, 14, 17);
        public static readonly Color Card = Color.FromArgb(23, 23, 28);
        public static readonly Color CardBorder = Color.FromArgb(36, 36, 44);
        public static readonly Color Input = Color.FromArgb(31, 31, 38);
        public static readonly Color InputBorder = Color.FromArgb(50, 50, 60);
        public static readonly Color InputHover = Color.FromArgb(74, 74, 88);
        public static readonly Color Hover = Color.FromArgb(40, 40, 49);
        public static readonly Color Pressed = Color.FromArgb(50, 50, 61);
        public static readonly Color Text = Color.FromArgb(237, 237, 242);
        public static readonly Color SubText = Color.FromArgb(152, 152, 166);
        public static readonly Color Faint = Color.FromArgb(98, 98, 112);
        public static readonly Color ToggleOff = Color.FromArgb(58, 58, 70);
        public static readonly Color Accent = Color.FromArgb(239, 68, 68);
        public static readonly Color AccentHover = Color.FromArgb(248, 99, 99);
        public static readonly Color AccentPressed = Color.FromArgb(205, 52, 52);
        public static readonly Color AccentDim = Color.FromArgb(92, 40, 44);
        public static readonly Color Success = Color.FromArgb(52, 211, 153);
        public static readonly Color Warn = Color.FromArgb(251, 191, 36);
        public static readonly Color Error = Color.FromArgb(248, 113, 113);
        public static readonly Color Info = Color.FromArgb(125, 162, 247);
        public static readonly Color Tip = Color.FromArgb(196, 140, 252);
        public static readonly Color LogText = Color.FromArgb(196, 196, 206);
        public static readonly Color LogBg = Color.FromArgb(18, 18, 22);

        // ---- Fluent / MDL2 icon glyphs ----
        public static readonly string GDownload = G(0xE896), GSettings = G(0xE713), GRefresh = G(0xE72C),
            GFolder = G(0xE838), GPaste = G(0xE77F), GClear = G(0xE894), GStop = G(0xE71A), GBrowse = G(0xE8DA),
            GCheck = G(0xE73E), GLink = G(0xE71B), GUpdate = G(0xE777), GAdd = G(0xE710);
        static string G(int code) { return ((char)code).ToString(); }

        // ---- DPI ----
        public static float S = 1f;
        public static int D(float v) { return (int)Math.Round(v * S); }

        static string uiFamily = "Segoe UI", semiboldFamily, iconFamily, monoFamily;

        public static void Init()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero)) S = g.DpiX / 96f;
            }
            catch { S = 1f; }
            if (S < 1f) S = 1f;

            var names = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var fc = new InstalledFontCollection())
                foreach (FontFamily f in fc.Families) names.Add(f.Name);

            uiFamily = names.Contains("Segoe UI") ? "Segoe UI" : SystemFonts.MessageBoxFont.FontFamily.Name;
            semiboldFamily = names.Contains("Segoe UI Semibold") ? "Segoe UI Semibold" : null;
            iconFamily = names.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons"
                       : names.Contains("Segoe MDL2 Assets") ? "Segoe MDL2 Assets" : null;
            monoFamily = names.Contains("Cascadia Mono") ? "Cascadia Mono"
                       : names.Contains("Consolas") ? "Consolas" : FontFamily.GenericMonospace.Name;
        }

        public static Font Ui(float size) { return new Font(uiFamily, size, FontStyle.Regular); }

        public static Font Semibold(float size)
        {
            return semiboldFamily != null ? new Font(semiboldFamily, size, FontStyle.Regular) : new Font(uiFamily, size, FontStyle.Bold);
        }

        public static Font Mono(float size) { return new Font(monoFamily, size, FontStyle.Regular); }

        /// <summary>Icon font, or null when the PC has no Fluent/MDL2 font (then buttons are text-only).</summary>
        public static Font Icons(float size) { return iconFamily != null ? new Font(iconFamily, size, FontStyle.Regular) : null; }

        // ---- drawing helpers ----
        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Rectangle r, float radius, Color fill, Color border)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
            using (var path = Round(rf, radius))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                if (border != Color.Empty && border.A > 0)
                    using (var pen = new Pen(border, 1f)) g.DrawPath(pen, path);
            }
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        /// <summary>Draws the app's logo mark (rounded red square with a download arrow).</summary>
        public static void DrawLogo(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Round(r, r.Width * 0.24f))
            using (var lg = new LinearGradientBrush(r, Color.FromArgb(248, 90, 80), Color.FromArgb(200, 38, 52), 90f))
                g.FillPath(lg, path);
            float u = r.Width / 32f;
            using (var w = new SolidBrush(Color.White))
            {
                float cx = r.X + r.Width / 2f;
                g.FillRectangle(w, cx - 2.2f * u, r.Y + 6 * u, 4.4f * u, 10 * u);
                g.FillPolygon(w, new[] { new PointF(cx - 7.5f * u, r.Y + 14.5f * u), new PointF(cx + 7.5f * u, r.Y + 14.5f * u), new PointF(cx, r.Y + 22.5f * u) });
                using (var bar = Round(new RectangleF(cx - 8 * u, r.Y + 24.5f * u, 16 * u, 2.6f * u), 1.3f * u)) g.FillPath(w, bar);
            }
        }

        // ---- Windows niceties (no-ops elsewhere) ----
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        /// <summary>Dark title bar (Win10 20H1+) and, on Windows 11, a caption colored like the window.</summary>
        public static void DarkTitleBar(Form f)
        {
            if (!Tools.IsWindows) return;
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(f.Handle, 20, ref on, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref on, 4);
                int caption = Bg.R | (Bg.G << 8) | (Bg.B << 16);
                DwmSetWindowAttribute(f.Handle, 35, ref caption, 4); // DWMWA_CAPTION_COLOR (Win11, ignored before)
                int border = CardBorder.R | (CardBorder.G << 8) | (CardBorder.B << 16);
                DwmSetWindowAttribute(f.Handle, 34, ref border, 4);  // DWMWA_BORDER_COLOR
            }
            catch { }
        }

        /// <summary>Rounded corners for popup menus on Windows 11.</summary>
        public static void RoundPopup(IntPtr hwnd)
        {
            if (!Tools.IsWindows) return;
            try { int pref = 3; DwmSetWindowAttribute(hwnd, 33, ref pref, 4); } catch { }
        }

        /// <summary>Dark scrollbars on text boxes (Windows 10 1809+).</summary>
        public static void DarkScrollbars(Control c)
        {
            if (!Tools.IsWindows) return;
            EventHandler apply = delegate { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } };
            if (c.IsHandleCreated) apply(c, EventArgs.Empty);
            c.HandleCreated += apply;
        }

        /// <summary>A dark, owner-drawn tooltip.</summary>
        public static ToolTip MakeToolTip()
        {
            var tip = new ToolTip();
            tip.AutoPopDelay = 20000;
            tip.InitialDelay = 450;
            tip.OwnerDraw = true;
            var font = Ui(9f);
            int pad = D(10);
            tip.Popup += delegate(object s, PopupEventArgs e)
            {
                Size sz = TextRenderer.MeasureText(tip.GetToolTip(e.AssociatedControl), font);
                e.ToolTipSize = new Size(sz.Width + pad * 2, sz.Height + pad * 2 - D(4));
            };
            tip.Draw += delegate(object s, DrawToolTipEventArgs e)
            {
                using (var b = new SolidBrush(Input)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var p = new Pen(InputBorder)) e.Graphics.DrawRectangle(p, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                var tr = new Rectangle(pad, pad - D(2), e.Bounds.Width - pad * 2, e.Bounds.Height - pad * 2 + D(4));
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, font, tr, Text, TextFormatFlags.Left | TextFormatFlags.Top);
            };
            return tip;
        }
    }

    /// <summary>Renders drop-down menus dark with rounded hover highlights.</summary>
    class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColors()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(Theme.Input)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var p = new Pen(Theme.InputBorder))
                e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected) return;
            var r = new Rectangle(Theme.D(4), 1, e.Item.Width - Theme.D(8), e.Item.Height - 2);
            Theme.FillRound(e.Graphics, r, Theme.D(5), Theme.Hover, Color.Empty);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var mi = e.Item as ToolStripMenuItem;
            e.TextColor = mi != null && mi.Checked ? Theme.Text : Theme.LogText;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            var g = e.Graphics;
            if (r.Width <= 0) r = new Rectangle(Theme.D(6), 0, Theme.D(16), e.Item.Height);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int d = Theme.D(6);
            using (var b = new SolidBrush(Theme.Accent))
                g.FillEllipse(b, r.X + (r.Width - d) / 2, (e.Item.Height - d) / 2, d, d);
        }
    }

    class DarkMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Input; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Input; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Input; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Input; } }
        public override Color MenuBorder { get { return Theme.InputBorder; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return Theme.Hover; } }
        public override Color CheckBackground { get { return Theme.Input; } }
        public override Color CheckSelectedBackground { get { return Theme.Hover; } }
        public override Color CheckPressedBackground { get { return Theme.Hover; } }
        public override Color SeparatorDark { get { return Theme.InputBorder; } }
        public override Color SeparatorLight { get { return Theme.InputBorder; } }
    }
}
