using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace ResolutionTray
{
    // Nakładka z ulubionymi rozdzielczościami: przyciemnione tło na całym ekranie i panel z kafelkami.
    // Mysz, strzałki, Tab / Shift+Tab, Enter, cyfry 1-9, Esc.
    internal sealed class OverlayForm : Form
    {
        private sealed class Tile
        {
            public int Width, Height, Hz;
            public bool IsCurrent, IsNative, IsFavorite;
            public Rectangle Bounds;
        }

        private static OverlayForm _open;

        private readonly Form _backdrop;
        private readonly List<Tile> _tiles = new List<Tile>();
        private readonly DisplayInfo _display;
        private readonly Action<DisplayInfo, int, int, int> _onPick;
        private readonly Timer _fade;
        private readonly bool _hasFavorites;
        private int _cols;
        private int _sel;
        private int _hover = -1;
        private bool _closing;

        private static int S(int px) { return Theme.S(px); }

        private static readonly int TileW = Theme.S(204), TileH = Theme.S(200), Gap = Theme.S(16), Pad = Theme.S(32);
        private static readonly int HeaderH = Theme.S(92), FooterH = Theme.S(64);

        // Otwiera nakładkę albo zamyka ją, jeśli już jest otwarta.
        public static void Toggle(Action<DisplayInfo, int, int, int> onPick)
        {
            if (_open != null && !_open.IsDisposed) { _open.CloseOverlay(); return; }
            Screen screen = Screen.FromPoint(Cursor.Position);
            List<DisplayInfo> displays = DisplayManager.GetDisplays();
            DisplayInfo d = displays.FirstOrDefault(x => string.Equals(x.DeviceName, screen.DeviceName, StringComparison.OrdinalIgnoreCase))
                            ?? displays.FirstOrDefault(x => x.IsPrimary) ?? displays.FirstOrDefault();
            if (d == null) return;
            _open = new OverlayForm(d, screen, onPick);
            _open.ShowOverlay();
        }

        private OverlayForm(DisplayInfo display, Screen screen, Action<DisplayInfo, int, int, int> onPick)
        {
            _display = display;
            _onPick = onPick;
            Palette p = Theme.Current;

            // --- kafelki: ulubione + natywna
            bool gpu = AppSettings.GpuScaling;
            HashSet<string> fav = new HashSet<string>(AppSettings.Favorites);
            List<ResolutionOption> options = DisplayManager.Options(display, gpu);
            foreach (ResolutionOption o in options.Where(o => fav.Contains(o.Key)))
                _tiles.Add(MakeTile(o, true));
            _hasFavorites = _tiles.Count > 0;
            ResolutionOption native = options.FirstOrDefault(o => o.Width == display.Native.Width && o.Height == display.Native.Height);
            if (native != null && !fav.Contains(native.Key)) _tiles.Add(MakeTile(native, false));
            int cur = _tiles.FindIndex(t => t.IsCurrent);
            _sel = cur >= 0 ? cur : 0;

            // --- rozmiar panelu
            Rectangle area = screen.WorkingArea;
            int maxCols = Math.Max(1, (area.Width - 2 * Pad - S(80) + Gap) / (TileW + Gap));
            _cols = Math.Max(1, Math.Min(Math.Min(_tiles.Count, 5), maxCols));
            int rows = Math.Max(1, (_tiles.Count + _cols - 1) / _cols);
            int gridW = _cols * TileW + (_cols - 1) * Gap;
            int w = Math.Max(gridW + 2 * Pad, S(640));
            int h = HeaderH + rows * TileH + (rows - 1) * Gap + FooterH + S(8);
            int gx = (w - gridW) / 2;
            for (int i = 0; i < _tiles.Count; i++)
                _tiles[i].Bounds = new Rectangle(gx + (i % _cols) * (TileW + Gap), HeaderH + (i / _cols) * (TileH + Gap), TileW, TileH);

            Text = AppInfo.Name;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = p.Surface;
            Size = new Size(w, h);
            Location = new Point(screen.Bounds.X + (screen.Bounds.Width - w) / 2, screen.Bounds.Y + (screen.Bounds.Height - h) / 2);
            Opacity = 0;

            // --- przyciemnione tło
            _backdrop = new Form();
            _backdrop.FormBorderStyle = FormBorderStyle.None;
            _backdrop.StartPosition = FormStartPosition.Manual;
            _backdrop.Bounds = screen.Bounds;
            _backdrop.ShowInTaskbar = false;
            _backdrop.TopMost = true;
            _backdrop.BackColor = Color.Black;
            _backdrop.Opacity = 0;
            _backdrop.Cursor = Cursors.Default;
            _backdrop.MouseDown += delegate { CloseOverlay(); };

            _fade = new Timer();
            _fade.Interval = 15;
            _fade.Tick += delegate
            {
                double step = 0.12;
                Opacity = Math.Min(1.0, Opacity + step);
                _backdrop.Opacity = Math.Min(0.6, _backdrop.Opacity + step * 0.6);
                if (Opacity >= 1.0) _fade.Stop();
            };
        }

        private Tile MakeTile(ResolutionOption o, bool favorite)
        {
            Tile t = new Tile();
            t.Width = o.Width;
            t.Height = o.Height;
            t.Hz = o.Rates.Contains(_display.Current.Frequency) ? _display.Current.Frequency : o.Rates.Max();
            t.IsCurrent = o.Width == _display.Current.Width && o.Height == _display.Current.Height;
            t.IsNative = o.Width == _display.Native.Width && o.Height == _display.Native.Height;
            t.IsFavorite = favorite;
            return t;
        }

        private void ShowOverlay()
        {
            _backdrop.Show();
            Show(_backdrop);
            Activate();
            Focus();
            _fade.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.RoundCorners(Handle);
            try
            {
                int border = Theme.Current.Border.R | (Theme.Current.Border.G << 8) | (Theme.Current.Border.B << 16);
                NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_BORDER_COLOR, ref border, 4);
            }
            catch { }
        }

        // Kliknięcie poza nakładką (np. Alt+Tab) zamyka ją.
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!_closing && Opacity > 0.5) BeginInvoke((MethodInvoker)CloseOverlay);
        }

        private void CloseOverlay()
        {
            if (_closing) return;
            _closing = true;
            _fade.Stop();
            _open = null;
            Close();
            _backdrop.Close();
        }

        protected override void Dispose(bool disposing)
        {
            // Tła nie zwalniamy tutaj: jest właścicielem tego okna i zwolnienie go stąd
            // wywołałoby ponownie Dispose tego okna (nieskończona rekurencja). Zamyka je CloseOverlay.
            if (disposing) _fade.Dispose();
            base.Dispose(disposing);
        }

        private void Pick(int index)
        {
            if (index < 0 || index >= _tiles.Count) return;
            Tile t = _tiles[index];
            DisplayInfo d = _display;
            Action<DisplayInfo, int, int, int> cb = _onPick;
            CloseOverlay();
            if (cb != null) cb(d, t.Width, t.Height, t.Hz);
        }

        // ---------------------------------------------------------- Klawiatura

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            int n = _tiles.Count;
            switch (keyData)
            {
                case Keys.Escape: CloseOverlay(); return true;
                case Keys.Enter:
                case Keys.Space: Pick(_sel); return true;
                case Keys.Left: Select(_sel - 1 < 0 ? n - 1 : _sel - 1); return true;
                case Keys.Right: Select(_sel + 1 >= n ? 0 : _sel + 1); return true;
                case Keys.Up: if (_sel - _cols >= 0) Select(_sel - _cols); return true;
                case Keys.Down: Select(_sel + _cols < n ? _sel + _cols : (_sel / _cols < (n - 1) / _cols ? n - 1 : _sel)); return true;
                case Keys.Tab: Select(_sel + 1 >= n ? 0 : _sel + 1); return true;
                case Keys.Shift | Keys.Tab: Select(_sel - 1 < 0 ? n - 1 : _sel - 1); return true;
                case Keys.Home: Select(0); return true;
                case Keys.End: Select(n - 1); return true;
            }
            Keys k = keyData & Keys.KeyCode;
            if ((keyData & Keys.Modifiers) == Keys.None)
            {
                if (k >= Keys.D1 && k <= Keys.D9) { Pick(k - Keys.D1); return true; }
                if (k >= Keys.NumPad1 && k <= Keys.NumPad9) { Pick(k - Keys.NumPad1); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void Select(int index)
        {
            if (index < 0 || index >= _tiles.Count || index == _sel) return;
            Invalidate(_tiles[_sel].Bounds);
            _sel = index;
            Invalidate(_tiles[_sel].Bounds);
        }

        // ---------------------------------------------------------- Mysz

        private int HitTest(Point pt)
        {
            for (int i = 0; i < _tiles.Count; i++) if (_tiles[i].Bounds.Contains(pt)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = HitTest(e.Location);
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            if (i != _hover)
            {
                if (_hover >= 0 && _hover < _tiles.Count) Invalidate(_tiles[_hover].Bounds);
                _hover = i;
                if (i >= 0) { Select(i); Invalidate(_tiles[i].Bounds); }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover >= 0 && _hover < _tiles.Count) Invalidate(_tiles[_hover].Bounds);
            _hover = -1;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left) Pick(HitTest(e.Location));
        }

        // ---------------------------------------------------------- Rysowanie

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = Theme.Current;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // nagłówek
            string title = L.T("Ulubione rozdzielczości", "Favorite resolutions");
            TextRenderer.DrawText(g, title, Theme.SemiBold(17f), new Point(Pad - S(2), S(24)), p.Text, p.Surface);
            string sub = _display.MonitorName + "  ·  " + _display.Current.FullText;
            if (AppSettings.GpuScaling && _display.SignalWidth > 0)
                sub += "  ·  " + L.T("sygnał ", "signal ") + DisplayMode.Format(_display.SignalWidth, _display.SignalHeight);
            if (!_hasFavorites)
                sub = L.T("Brak ulubionych - dodaj je serduszkiem w oknie aplikacji (sekcja Monitory)",
                          "No favorites yet - add them with the heart in the app window (Displays)");
            TextRenderer.DrawText(g, sub, Theme.UiFont(9.5f), new Rectangle(Pad, S(60), Width - 2 * Pad, S(22)), p.TextMuted, p.Surface,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            for (int i = 0; i < _tiles.Count; i++)
                if (e.ClipRectangle.IntersectsWith(_tiles[i].Bounds)) DrawTile(g, _tiles[i], i);

            // stopka z podpowiedziami klawiszy
            int fy = Height - FooterH / 2 - S(4);
            using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, Pad, Height - FooterH, Width - Pad, Height - FooterH);
            int x = Pad;
            x = Hint(g, new[] { "←", "↑", "→", "↓" }, L.T("lub", "or"), x, fy);
            x = Hint(g, new[] { "Tab" }, L.T("wybór", "select"), x - S(6), fy);
            x = Hint(g, new[] { "Enter" }, L.T("zastosuj", "apply"), x + S(14), fy);
            x = Hint(g, new[] { "1–9" }, L.T("szybki wybór", "quick pick"), x + S(14), fy);
            Hint(g, new[] { "Esc" }, L.T("zamknij", "close"), x + S(14), fy);
        }

        private int Hint(Graphics g, string[] keys, string label, int x, int cy)
        {
            Palette p = Theme.Current;
            x = KeyCaps.Draw(g, keys, x, cy, p.Surface) + S(4);
            Size ts = TextRenderer.MeasureText(g, label, Theme.UiFont(9f), Size.Empty, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, label, Theme.UiFont(9f), new Point(x, cy - ts.Height / 2), p.TextMuted, p.Surface, TextFormatFlags.NoPadding);
            return x + ts.Width + S(10);
        }

        private void DrawTile(Graphics g, Tile t, int index)
        {
            Palette p = Theme.Current;
            bool selected = index == _sel;
            Rectangle b = t.Bounds;
            RectangleF r = new RectangleF(b.X + 0.5f, b.Y + 0.5f, b.Width - 1, b.Height - 1);
            Color fill = selected ? (p.IsDark ? Theme.Blend(p.Card, p.Accent, 0.16f) : Theme.Blend(Color.White, p.Accent, 0.08f)) : p.Card;
            using (SolidBrush clear = new SolidBrush(p.Surface)) g.FillRectangle(clear, b);
            Theme.FillRound(g, fill, r, S(14));
            Theme.DrawRound(g, selected ? p.Accent : (t.IsCurrent ? Theme.Blend(p.Border, p.Accent, 0.5f) : p.Border), r, S(14), selected ? Theme.Sf(2f) : 1f);

            // numer do szybkiego wyboru
            if (index < 9)
                TextRenderer.DrawText(g, (index + 1).ToString(), Theme.SemiBold(9f), new Point(b.X + S(14), b.Y + S(12)), p.TextMuted, fill, TextFormatFlags.NoPadding);
            if (t.IsFavorite)
                ModeList.DrawHeart(g, new RectangleF(b.Right - S(30), b.Y + S(13), S(16), S(16)), true, ModeList.HeartColor);

            // podgląd proporcji
            float maxW = S(116), maxH = S(46);
            float scale = Math.Min(maxW / t.Width, maxH / t.Height);
            float pw = t.Width * scale, ph = t.Height * scale;
            RectangleF pr = new RectangleF(b.X + (b.Width - pw) / 2, b.Y + S(22) + (maxH - ph) / 2, pw, ph);
            Color previewFill = t.IsCurrent ? p.Accent : (selected ? Theme.Blend(fill, p.Accent, 0.35f) : Theme.Blend(p.Card, p.TextMuted, 0.18f));
            Theme.FillRound(g, previewFill, pr, S(4));
            Theme.DrawRound(g, t.IsCurrent ? p.AccentHover : Theme.Blend(p.Border, p.TextMuted, 0.3f), pr, S(4), 1f);

            // teksty
            TextRenderer.DrawText(g, DisplayMode.Format(t.Width, t.Height), Theme.SemiBold(15f),
                new Rectangle(b.X, b.Y + S(80), b.Width, S(30)), p.Text, fill, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            double mpix = (double)t.Width * t.Height / 1000000.0;
            TextRenderer.DrawText(g, DisplayMode.Aspect(t.Width, t.Height) + "   ·   " + mpix.ToString("0.00", CultureInfo.CurrentCulture) + " MPix",
                Theme.SemiBold(9.5f), new Rectangle(b.X, b.Y + S(112), b.Width, S(20)), Theme.Blend(p.Text, p.TextMuted, 0.4f), fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            long pixels = (long)t.Width * t.Height;
            TextRenderer.DrawText(g, pixels.ToString("N0", CultureInfo.CurrentCulture) + " " + L.T("pikseli", "pixels"),
                Theme.UiFont(8.5f), new Rectangle(b.X, b.Y + S(133), b.Width, S(18)), p.TextMuted, fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            // pigułki: Hz, bieżąca, natywna
            List<string> pills = new List<string> { t.Hz + " Hz" };
            if (t.IsCurrent) pills.Add(L.T("BIEŻĄCA", "CURRENT"));
            if (t.IsNative) pills.Add(L.T("NATYWNA", "NATIVE"));
            Font pf = Theme.UiFont(7.5f, FontStyle.Bold);
            int total = 0;
            foreach (string s in pills) total += TextRenderer.MeasureText(g, s, pf, Size.Empty, TextFormatFlags.NoPadding).Width + S(14) + S(6);
            int px = b.X + (b.Width - (total - S(6))) / 2;
            int py = b.Bottom - S(28);
            for (int i = 0; i < pills.Count; i++)
            {
                Color pfill = i == 0 ? (p.IsDark ? p.Hover : p.Border) : (pills[i] == L.T("BIEŻĄCA", "CURRENT") ? p.Accent : (p.IsDark ? p.Border : p.Hover));
                Color ptext = pills[i] == L.T("BIEŻĄCA", "CURRENT") ? p.AccentText : p.Text;
                px += Theme.DrawPill(g, pills[i], px, py, pfill, ptext) + S(6);
            }
        }
    }
}
