using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ResolutionTray
{
    internal enum ThemeMode { Dark = 0, Light = 1, System = 2 }

    internal sealed class Palette
    {
        public bool IsDark;
        public Color Background;   // tło okna
        public Color Surface;      // główny panel / menu
        public Color Card;         // karty, listy
        public Color Hover;
        public Color Border;
        public Color Text;
        public Color TextMuted;
        public Color Accent;
        public Color AccentHover;
        public Color AccentText;
        public Color AccentSoft;   // tło zaznaczenia
        public Color Success;
        public Color Warning;
        public Color Danger;
    }

    internal static class Theme
    {
        public static readonly Palette DarkPalette = new Palette
        {
            IsDark = true,
            Background = Color.FromArgb(0x15, 0x16, 0x19),
            Surface = Color.FromArgb(0x1E, 0x1F, 0x23),
            Card = Color.FromArgb(0x27, 0x28, 0x2D),
            Hover = Color.FromArgb(0x33, 0x35, 0x3B),
            Border = Color.FromArgb(0x39, 0x3B, 0x42),
            Text = Color.FromArgb(0xEA, 0xEB, 0xEE),
            TextMuted = Color.FromArgb(0x96, 0x9A, 0xA3),
            Accent = Color.FromArgb(0x4C, 0x8D, 0xFF),
            AccentHover = Color.FromArgb(0x6B, 0xA2, 0xFF),
            AccentText = Color.White,
            AccentSoft = Color.FromArgb(0x22, 0x31, 0x4F),
            Success = Color.FromArgb(0x4A, 0xC2, 0x6B),
            Warning = Color.FromArgb(0xE0, 0xA8, 0x3A),
            Danger = Color.FromArgb(0xF2, 0x6B, 0x63),
        };

        public static readonly Palette LightPalette = new Palette
        {
            IsDark = false,
            Background = Color.FromArgb(0xF1, 0xF2, 0xF5),
            Surface = Color.White,
            Card = Color.FromArgb(0xF7, 0xF8, 0xFA),
            Hover = Color.FromArgb(0xE7, 0xEA, 0xEF),
            Border = Color.FromArgb(0xDA, 0xDD, 0xE2),
            Text = Color.FromArgb(0x1B, 0x1D, 0x21),
            TextMuted = Color.FromArgb(0x68, 0x6D, 0x76),
            Accent = Color.FromArgb(0x25, 0x63, 0xEB),
            AccentHover = Color.FromArgb(0x1D, 0x4E, 0xD8),
            AccentText = Color.White,
            AccentSoft = Color.FromArgb(0xDF, 0xE9, 0xFE),
            Success = Color.FromArgb(0x1A, 0x7F, 0x37),
            Warning = Color.FromArgb(0x9A, 0x67, 0x00),
            Danger = Color.FromArgb(0xCF, 0x22, 0x2E),
        };

        private static ThemeMode _mode = AppSettings.Theme;
        private static bool _systemDark = ReadSystemDark();

        public static event EventHandler Changed;

        static Theme()
        {
            SystemEvents.UserPreferenceChanged += delegate
            {
                bool now = ReadSystemDark();
                if (now != _systemDark)
                {
                    _systemDark = now;
                    if (_mode == ThemeMode.System) RaiseChanged();
                }
            };
        }

        public static ThemeMode Mode { get { return _mode; } }

        public static void SetMode(ThemeMode mode)
        {
            if (mode == _mode) return;
            _mode = mode;
            AppSettings.Theme = mode;
            RaiseChanged();
        }

        private static void RaiseChanged()
        {
            EventHandler h = Changed;
            if (h != null) h(null, EventArgs.Empty);
        }

        public static bool IsDark
        {
            get { return _mode == ThemeMode.Dark || (_mode == ThemeMode.System && _systemDark); }
        }

        public static Palette Current { get { return IsDark ? DarkPalette : LightPalette; } }

        private static bool ReadSystemDark()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0;
                }
            }
            catch { return true; }
        }

        // ---------------------------------------------------------- Skalowanie DPI

        private static float _scale = -1;

        public static float Scale
        {
            get
            {
                if (_scale < 0)
                {
                    using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) _scale = g.DpiX / 96f;
                }
                return _scale;
            }
        }

        public static int S(int px) { return (int)Math.Round(px * Scale); }
        public static float Sf(float px) { return px * Scale; }

        // ---------------------------------------------------------- Czcionki

        private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();

        public static Font UiFont(float size, FontStyle style)
        {
            string key = size + "|" + (int)style;
            Font f;
            if (!Fonts.TryGetValue(key, out f))
            {
                f = new Font("Segoe UI", size, style, GraphicsUnit.Point);
                Fonts[key] = f;
            }
            return f;
        }

        public static Font UiFont(float size) { return UiFont(size, FontStyle.Regular); }

        public static Font SemiBold(float size)
        {
            string key = "sb|" + size;
            Font f;
            if (!Fonts.TryGetValue(key, out f))
            {
                try { f = new Font("Segoe UI Semibold", size, FontStyle.Regular, GraphicsUnit.Point); }
                catch { f = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Point); }
                Fonts[key] = f;
            }
            return f;
        }

        // ---------------------------------------------------------- Okna

        public static void StyleWindow(Form form)
        {
            if (!form.IsHandleCreated) return;
            try
            {
                int dark = IsDark ? 1 : 0;
                NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, 4);
                int caption = ToColorRef(Current.Background);
                NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_CAPTION_COLOR, ref caption, 4);
                int text = ToColorRef(Current.Text);
                NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_TEXT_COLOR, ref text, 4);
            }
            catch { }
        }

        public static void RoundCorners(IntPtr hwnd)
        {
            try
            {
                int round = 2; // DWMWCP_ROUND
                NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, 4);
            }
            catch { }
        }

        // Ciemne paski przewijania w listach.
        public static void ThemeScrollbars(Control c)
        {
            try { NativeMethods.SetWindowTheme(c.Handle, IsDark ? "DarkMode_Explorer" : "Explorer", null); }
            catch { }
        }

        private static int ToColorRef(Color c) { return c.R | (c.G << 8) | (c.B << 16); }

        // ---------------------------------------------------------- Rysowanie

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Color color, RectangleF r, float radius)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (SolidBrush b = new SolidBrush(color))
                g.FillPath(b, p);
        }

        public static void DrawRound(Graphics g, Color color, RectangleF r, float radius, float width)
        {
            using (GraphicsPath p = RoundRect(r, radius))
            using (Pen pen = new Pen(color, width))
                g.DrawPath(pen, p);
        }

        // Etykieta w kształcie pigułki; zwraca jej szerokość.
        public static int DrawPill(Graphics g, string text, int x, int centerY, Color fill, Color textColor)
        {
            Font f = UiFont(7.5f, FontStyle.Bold);
            Size ts = TextRenderer.MeasureText(g, text, f, Size.Empty, TextFormatFlags.NoPadding);
            int w = ts.Width + S(14), h = ts.Height + S(6);
            Rectangle r = new Rectangle(x, centerY - h / 2, w, h);
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            FillRound(g, fill, r, h / 2f);
            g.SmoothingMode = old;
            TextRenderer.DrawText(g, text, f, r, textColor, fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return w;
        }

        public static Color Blend(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }
    }

    // ---------------------------------------------------------- Menu w zasobniku (ciemne / jasne)

    internal sealed class ThemedColorTable : ProfessionalColorTable
    {
        public ThemedColorTable() { UseSystemColors = false; }
        private static Palette P { get { return Theme.Current; } }

        public override Color ToolStripDropDownBackground { get { return P.Surface; } }
        public override Color MenuBorder { get { return P.Border; } }
        public override Color MenuItemBorder { get { return P.Hover; } }
        public override Color MenuItemSelected { get { return P.Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return P.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return P.Hover; } }
        public override Color MenuItemPressedGradientBegin { get { return P.Hover; } }
        public override Color MenuItemPressedGradientEnd { get { return P.Hover; } }
        public override Color ImageMarginGradientBegin { get { return P.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return P.Surface; } }
        public override Color ImageMarginGradientEnd { get { return P.Surface; } }
        public override Color SeparatorDark { get { return P.Border; } }
        public override Color SeparatorLight { get { return P.Border; } }
        public override Color CheckBackground { get { return P.Surface; } }
        public override Color CheckSelectedBackground { get { return P.Hover; } }
        public override Color CheckPressedBackground { get { return P.Hover; } }
    }

    internal sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        public ThemedMenuRenderer() : base(new ThemedColorTable()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(Theme.Current.Surface);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen pen = new Pen(Theme.Current.Border))
                e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(Theme.S(4), 1, e.Item.Width - Theme.S(8), e.Item.Height - 2);
            Theme.FillRound(g, Theme.Current.Hover, r, Theme.S(4));
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Item is ToolStripLabel || !e.Item.Enabled) e.TextColor = Theme.Current.TextMuted;
            else e.TextColor = Theme.Current.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Theme.Current.TextMuted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ImageRectangle;
            using (Pen pen = new Pen(Theme.Current.Accent, Theme.Sf(2f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new[]
                {
                    new PointF(r.Left + r.Width * 0.22f, r.Top + r.Height * 0.52f),
                    new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.72f),
                    new PointF(r.Left + r.Width * 0.80f, r.Top + r.Height * 0.30f),
                });
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(Theme.Current.Border))
                e.Graphics.DrawLine(pen, Theme.S(10), y, e.Item.Width - Theme.S(10), y);
        }
    }
}
