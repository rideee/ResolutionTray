using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ResolutionTray
{
    // Własne kontrolki rysowane w kolorach motywu.

    internal abstract class ThemedControl : Control
    {
        protected bool Hovered;
        protected bool Pressed;

        protected ThemedControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            // Bez fokusu: kliknięcie nie przewija panelu do kontrolki.
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Cursor = Cursors.Hand;
            Font = Theme.UiFont(9.75f);
        }

        protected Color ParentBack
        {
            get { return Parent != null ? Parent.BackColor : Theme.Current.Background; }
        }

        protected override void OnMouseEnter(EventArgs e) { Hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hovered = false; Pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected Graphics Prepare(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(ParentBack);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            return g;
        }
    }

    internal sealed class FlatButton : ThemedControl
    {
        public bool Primary;

        public FlatButton(string text, bool primary)
        {
            Primary = primary;
            Font = Theme.SemiBold(9.75f);
            Height = Theme.S(36);
            Text = text;
            FitWidth();
        }

        public void FitWidth()
        {
            Width = Math.Max(Theme.S(96), TextRenderer.MeasureText(Text, Font).Width + Theme.S(36));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            Palette p = Theme.Current;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill, text;
            if (Primary)
            {
                fill = !Enabled ? p.Hover : (Hovered ? p.AccentHover : p.Accent);
                text = Enabled ? p.AccentText : p.TextMuted;
                if (Pressed && Enabled) fill = Theme.Blend(fill, Color.Black, 0.12f);
            }
            else
            {
                fill = Hovered && Enabled ? p.Hover : p.Card;
                text = Enabled ? p.Text : p.TextMuted;
            }
            Theme.FillRound(g, fill, r, Theme.S(7));
            if (!Primary) Theme.DrawRound(g, p.Border, r, Theme.S(7), 1f);
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), text, fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // Przycisk-wybór (np. częstotliwość, motyw, zakładka).
    internal sealed class Chip : ThemedControl
    {
        private bool _selected;
        public object Value;

        public Chip(string text, object value)
        {
            Text = text;
            Value = value;
            Font = Theme.SemiBold(9.75f);
            Height = Theme.S(34);
            Width = Math.Max(Theme.S(64), TextRenderer.MeasureText(text, Font).Width + Theme.S(28));
        }

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            Palette p = Theme.Current;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = _selected ? p.AccentSoft : (Hovered ? p.Hover : p.Card);
            Color border = _selected ? p.Accent : p.Border;
            Color text = _selected ? (p.IsDark ? p.AccentHover : p.Accent) : p.Text;
            Theme.FillRound(g, fill, r, Theme.S(8));
            Theme.DrawRound(g, border, r, Theme.S(8), _selected ? Theme.Sf(1.5f) : 1f);
            TextRenderer.DrawText(g, Text, Font, Rectangle.Round(r), text, fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    internal sealed class ToggleSwitch : ThemedControl
    {
        private bool _checked;
        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            Size = new Size(Theme.S(42), Theme.S(24));
        }

        public bool Checked
        {
            get { return _checked; }
            set { _checked = value; Invalidate(); }
        }

        protected override void OnClick(EventArgs e)
        {
            _checked = !_checked;
            Invalidate();
            EventHandler h = CheckedChanged;
            if (h != null) h(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            Palette p = Theme.Current;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color track = _checked ? (Hovered ? p.AccentHover : p.Accent) : (Hovered ? Theme.Blend(p.Border, p.TextMuted, 0.3f) : p.Border);
            Theme.FillRound(g, track, r, r.Height / 2);
            float d = r.Height - Theme.Sf(6);
            float x = _checked ? r.Right - d - Theme.Sf(3) : r.X + Theme.Sf(3);
            using (SolidBrush b = new SolidBrush(_checked ? Color.White : (p.IsDark ? p.TextMuted : Color.White)))
                g.FillEllipse(b, x, r.Y + Theme.Sf(3), d, d);
        }
    }

    // Klikalny tekst (link).
    internal sealed class LinkText : ThemedControl
    {
        public LinkText(string text)
        {
            Text = text;
            Font = Theme.SemiBold(9.75f);
            Size = new Size(TextRenderer.MeasureText(text, Font).Width + Theme.S(4), Theme.S(24));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            Palette p = Theme.Current;
            Color c = Hovered ? p.AccentHover : p.Accent;
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, c, ParentBack, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }
    }

    // Zwykły panel z podwójnym buforowaniem i pełnym odświeżeniem przy zmianie rozmiaru
    // (bez tego przy przeciąganiu krawędzi okna zostają ślady starego rysunku).
    internal class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }
    }

    // Panel z zaokrąglonymi rogami.
    internal class RoundedPanel : Panel
    {
        public Color BorderColor = Color.Empty;
        public int Radius = Theme.S(12);

        public RoundedPanel(Color fill)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            BackColor = fill;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, BackColor, r, Radius);
            if (BorderColor != Color.Empty) Theme.DrawRound(g, BorderColor, r, Radius, 1f);
        }
    }

    // Nagłówek sekcji: tekst po lewej (wersaliki) i opcjonalna podpowiedź po prawej.
    internal sealed class SectionHeader : Control
    {
        public string Hint;

        public SectionHeader(string text, string hint)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = text;
            Hint = hint;
            Height = Theme.S(34);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color back = Parent != null ? Parent.BackColor : Theme.Current.Background;
            g.Clear(back);
            Palette p = Theme.Current;
            Rectangle r = new Rectangle(0, 0, Width, Height - Theme.S(6));
            TextRenderer.DrawText(g, Text, Theme.UiFont(8.25f, FontStyle.Bold), r, p.TextMuted, back,
                TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
            if (!string.IsNullOrEmpty(Hint))
                TextRenderer.DrawText(g, Hint, Theme.UiFont(8.25f), r, p.TextMuted, back,
                    TextFormatFlags.Right | TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
        }
    }

    // Blok tekstu z zawijaniem, który sam dopasowuje wysokość do szerokości.
    internal sealed class TextBlock : Control
    {
        public Color TextColor;

        public TextBlock(string text, Font font, Color color)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = text;
            Font = font;
            TextColor = color;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width <= 0) return;
            int h = TextRenderer.MeasureText(Text, Font, new Size(Width, 0), TextFormatFlags.WordBreak).Height;
            if (h != Height) Height = h;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color back = Parent != null ? Parent.BackColor : Theme.Current.Background;
            e.Graphics.Clear(back);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, TextColor, back, TextFormatFlags.WordBreak | TextFormatFlags.Left);
        }
    }

    // Karta monitora w lewej kolumnie.
    internal sealed class MonitorCard : ThemedControl
    {
        public readonly DisplayInfo Info;
        public bool Selected;

        public MonitorCard(DisplayInfo info)
        {
            Info = info;
            Size = new Size(Theme.S(288), Theme.S(96));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            Palette p = Theme.Current;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = Selected ? p.AccentSoft : (Hovered ? p.Hover : p.Card);
            Theme.FillRound(g, fill, r, Theme.S(12));
            Theme.DrawRound(g, Selected ? p.Accent : p.Border, r, Theme.S(12), Selected ? Theme.Sf(1.5f) : 1f);

            // ikonka monitora
            Color glyph = Selected ? p.Accent : p.TextMuted;
            RectangleF scr = new RectangleF(Theme.S(16), Theme.S(22), Theme.S(36), Theme.S(24));
            Theme.DrawRound(g, glyph, scr, Theme.S(3), Theme.Sf(2f));
            using (Pen pen = new Pen(glyph, Theme.Sf(2f)))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                float cx = scr.X + scr.Width / 2;
                g.DrawLine(pen, cx, scr.Bottom + Theme.Sf(1), cx, scr.Bottom + Theme.Sf(6));
                g.DrawLine(pen, cx - Theme.Sf(8), scr.Bottom + Theme.Sf(7), cx + Theme.Sf(8), scr.Bottom + Theme.Sf(7));
            }
            TextRenderer.DrawText(g, Info.Number.ToString(), Theme.UiFont(8.25f, FontStyle.Bold), Rectangle.Round(scr), glyph, fill,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int x = Theme.S(66);
            int right = Width - Theme.S(14);
            int badgeW = 0;
            if (Info.IsPrimary)
            {
                Size bs = TextRenderer.MeasureText(g, L.T("GŁÓWNY", "PRIMARY"), Theme.UiFont(7.5f, FontStyle.Bold), Size.Empty, TextFormatFlags.NoPadding);
                badgeW = bs.Width + Theme.S(14);
                Theme.DrawPill(g, L.T("GŁÓWNY", "PRIMARY"), right - badgeW, Theme.S(24), p.IsDark ? p.Hover : p.Border, p.Text);
            }

            TextRenderer.DrawText(g, Info.MonitorName, Theme.SemiBold(10.5f),
                new Rectangle(x, Theme.S(12), right - x - badgeW - Theme.S(6), Theme.S(24)), p.Text, fill,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, L.T("Ekran ", "Display ") + Info.Number + " · " + Info.Connection, Theme.UiFont(8.75f),
                new Rectangle(x, Theme.S(36), right - x, Theme.S(20)), p.TextMuted, fill,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Info.Current.ResolutionText + "  ·  " + Info.Current.Frequency + " Hz", Theme.SemiBold(10f),
                new Rectangle(x, Theme.S(58), right - x, Theme.S(24)), Selected ? (p.IsDark ? p.AccentHover : p.Accent) : p.Text, fill,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    // Szczegóły wybranego monitora (siatka etykieta / wartość).
    internal sealed class InfoPanel : Control
    {
        public string Title = "";
        public string Subtitle = "";
        public readonly List<KeyValuePair<string, string>> Items = new List<KeyValuePair<string, string>>();

        public InfoPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Theme.S(222);
        }

        // Wysokość dopasowana do liczby pozycji (3 kolumny).
        public void FitHeight()
        {
            int rows = (Items.Count + 2) / 3;
            Height = Theme.S(80) + rows * Theme.S(46) + Theme.S(6);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = Theme.Current;
            Color back = Parent != null ? Parent.BackColor : p.Background;
            g.Clear(back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRound(g, p.Card, r, Theme.S(12));
            Theme.DrawRound(g, p.Border, r, Theme.S(12), 1f);

            int pad = Theme.S(20);
            TextRenderer.DrawText(g, Title, Theme.SemiBold(15f), new Rectangle(pad, Theme.S(14), Width - 2 * pad, Theme.S(32)), p.Text, p.Card,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, Subtitle, Theme.UiFont(9f), new Rectangle(pad, Theme.S(46), Width - 2 * pad, Theme.S(20)), p.TextMuted, p.Card,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            int top = Theme.S(80);
            using (Pen pen = new Pen(p.Border))
                g.DrawLine(pen, pad, top - Theme.S(8), Width - pad, top - Theme.S(8));

            int cols = 3;
            int colW = (Width - 2 * pad) / cols;
            int rowH = Theme.S(46);
            for (int i = 0; i < Items.Count; i++)
            {
                int cx = pad + (i % cols) * colW;
                int cy = top + (i / cols) * rowH;
                TextRenderer.DrawText(g, Items[i].Key, Theme.UiFont(8.25f), new Rectangle(cx, cy, colW - Theme.S(10), Theme.S(18)), p.TextMuted, p.Card,
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, Items[i].Value, Theme.SemiBold(10f), new Rectangle(cx, cy + Theme.S(17), colW - Theme.S(10), Theme.S(22)), p.Text, p.Card,
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ---------------------------------------------------------- Nawigacja

    internal enum NavIcon { Displays, Custom, Options, Info, Help, Hotkeys, Hardware }

    // Pozycja menu bocznego w oknie głównym.
    internal sealed class NavItem : ThemedControl
    {
        public readonly NavIcon Icon;
        public string Badge;          // np. "NVIDIA" - funkcja tylko dla określonych kart
        private bool _selected;

        public static readonly Color NvidiaGreen = Color.FromArgb(0x76, 0xB9, 0x00);

        public NavItem(string text, NavIcon icon)
        {
            Text = text;
            Icon = icon;
            Font = Theme.SemiBold(10f);
            Size = new Size(Theme.S(258), Theme.S(42));
        }

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = Prepare(e);
            Palette p = Theme.Current;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = _selected ? p.AccentSoft : (Hovered ? p.Hover : ParentBack);
            if (_selected || Hovered) Theme.FillRound(g, fill, r, Theme.S(8));
            if (_selected)
                Theme.FillRound(g, p.Accent, new RectangleF(Theme.S(3), Theme.S(11), Theme.S(3), Height - Theme.S(22)), Theme.S(2));

            Color fg = _selected ? (p.IsDark ? p.AccentHover : p.Accent) : p.Text;
            Color icon = _selected ? fg : p.TextMuted;
            DrawIcon(g, Icon, new RectangleF(Theme.S(16), (Height - Theme.S(18)) / 2f, Theme.S(18), Theme.S(18)), icon);
            int textRight = Width - Theme.S(8);
            if (!string.IsNullOrEmpty(Badge))
            {
                Size bs = TextRenderer.MeasureText(g, Badge, Theme.UiFont(7.5f, FontStyle.Bold), Size.Empty, TextFormatFlags.NoPadding);
                int bw = bs.Width + Theme.S(14);
                Theme.DrawPill(g, Badge, Width - bw - Theme.S(8), Height / 2, NvidiaGreen, Color.Black);
                textRight = Width - bw - Theme.S(14);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Theme.S(46), 0, textRight - Theme.S(46), Height), fg, fill,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        // Proste ikonki wektorowe.
        public static void DrawIcon(Graphics g, NavIcon icon, RectangleF r, Color c)
        {
            using (Pen pen = new Pen(c, Theme.Sf(1.7f)))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                switch (icon)
                {
                    case NavIcon.Displays:
                        Theme.DrawRound(g, c, new RectangleF(x, y + h * 0.1f, w, h * 0.62f), Theme.S(2), pen.Width);
                        g.DrawLine(pen, x + w / 2, y + h * 0.72f, x + w / 2, y + h * 0.88f);
                        g.DrawLine(pen, x + w * 0.28f, y + h * 0.92f, x + w * 0.72f, y + h * 0.92f);
                        break;
                    case NavIcon.Custom:
                        Theme.DrawRound(g, c, new RectangleF(x + 1, y + 1, w - 2, h - 2), Theme.S(3), pen.Width);
                        g.DrawLine(pen, x + w / 2, y + h * 0.28f, x + w / 2, y + h * 0.72f);
                        g.DrawLine(pen, x + w * 0.28f, y + h / 2, x + w * 0.72f, y + h / 2);
                        break;
                    case NavIcon.Options:
                        float cx = x + w / 2, cy = y + h / 2;
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * Math.PI / 4;
                            g.DrawLine(pen, cx + (float)Math.Cos(a) * w * 0.32f, cy + (float)Math.Sin(a) * h * 0.32f,
                                            cx + (float)Math.Cos(a) * w * 0.48f, cy + (float)Math.Sin(a) * h * 0.48f);
                        }
                        g.DrawEllipse(pen, cx - w * 0.3f, cy - h * 0.3f, w * 0.6f, h * 0.6f);
                        g.DrawEllipse(pen, cx - w * 0.11f, cy - h * 0.11f, w * 0.22f, h * 0.22f);
                        break;
                    case NavIcon.Info:
                        g.DrawEllipse(pen, x + 1, y + 1, w - 2, h - 2);
                        g.DrawLine(pen, x + w / 2, y + h * 0.46f, x + w / 2, y + h * 0.72f);
                        using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, x + w / 2 - Theme.Sf(1.3f), y + h * 0.27f, Theme.Sf(2.6f), Theme.Sf(2.6f));
                        break;
                    case NavIcon.Hotkeys:
                        Theme.DrawRound(g, c, new RectangleF(x, y + h * 0.18f, w, h * 0.64f), Theme.S(3), pen.Width);
                        for (int i = 0; i < 3; i++)
                            g.DrawLine(pen, x + w * (0.25f + i * 0.25f), y + h * 0.38f, x + w * (0.25f + i * 0.25f) + 0.5f, y + h * 0.38f);
                        g.DrawLine(pen, x + w * 0.3f, y + h * 0.62f, x + w * 0.7f, y + h * 0.62f);
                        break;
                    case NavIcon.Hardware:
                        Theme.DrawRound(g, c, new RectangleF(x + w * 0.2f, y + h * 0.2f, w * 0.6f, h * 0.6f), Theme.S(2), pen.Width);
                        Theme.DrawRound(g, c, new RectangleF(x + w * 0.38f, y + h * 0.38f, w * 0.24f, h * 0.24f), 1, pen.Width);
                        for (int i = 0; i < 2; i++)
                        {
                            float o = 0.38f + i * 0.24f;
                            g.DrawLine(pen, x + w * o, y, x + w * o, y + h * 0.2f);
                            g.DrawLine(pen, x + w * o, y + h * 0.8f, x + w * o, y + h);
                            g.DrawLine(pen, x, y + h * o, x + w * 0.2f, y + h * o);
                            g.DrawLine(pen, x + w * 0.8f, y + h * o, x + w, y + h * o);
                        }
                        break;
                    case NavIcon.Help:
                        g.DrawEllipse(pen, x + 1, y + 1, w - 2, h - 2);
                        g.DrawArc(pen, x + w * 0.34f, y + h * 0.22f, w * 0.32f, h * 0.3f, 180, 230);
                        g.DrawLine(pen, x + w / 2, y + h * 0.52f, x + w / 2, y + h * 0.6f);
                        using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, x + w / 2 - Theme.Sf(1.3f), y + h * 0.7f, Theme.Sf(2.6f), Theme.Sf(2.6f));
                        break;
                }
            }
        }
    }

    // ---------------------------------------------------------- Listy

    internal sealed class ModeRow
    {
        public int Width, Height;
        public List<int> Rates = new List<int>();
        public bool IsCurrent, IsNative, IsCustom, IsFavorite;
        public string Key { get { return Width + "x" + Height; } }
    }

    internal abstract class ThemedListBox : ListBox
    {
        protected ThemedListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            IntegralHeight = false;
            ItemHeight = Theme.S(46);
            Font = Theme.UiFont(9.75f);
            BackColor = Theme.Current.Card;
            ForeColor = Theme.Current.Text;
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ThemeScrollbars(this);
        }

        // Wiersze mają elementy wyrównane do prawej - po zmianie szerokości trzeba odrysować całość.
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        protected void DrawRowBackground(DrawItemEventArgs e, out Color back)
        {
            Palette p = Theme.Current;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            back = selected ? p.Hover : p.Card;
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(p.Card)) g.FillRectangle(b, e.Bounds);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(e.Bounds.X + Theme.S(4), e.Bounds.Y + Theme.S(2), e.Bounds.Width - Theme.S(8), e.Bounds.Height - Theme.S(4));
            if (selected)
            {
                Theme.FillRound(g, p.Hover, r, Theme.S(8));
                Theme.FillRound(g, p.Accent, new RectangleF(r.X + Theme.S(4), r.Y + Theme.S(10), Theme.S(3), r.Height - Theme.S(20)), Theme.S(2));
            }
            else if (e.Index < Items.Count - 1)
            {
                using (Pen pen = new Pen(Theme.Blend(p.Card, p.Border, 0.6f)))
                    g.DrawLine(pen, e.Bounds.X + Theme.S(16), e.Bounds.Bottom - 1, e.Bounds.Right - Theme.S(16), e.Bounds.Bottom - 1);
            }
        }

        // Obszar akcji po prawej stronie wiersza (serduszko, "Usuń").
        protected abstract Rectangle ActionRect(Rectangle rowBounds);

        protected int ActionIndexAt(Point pt)
        {
            int i = IndexFromPoint(pt);
            if (i < 0 || i >= Items.Count) return -1;
            return ActionRect(GetItemRectangle(i)).Contains(pt) ? i : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = ActionIndexAt(e.Location) >= 0 ? Cursors.Hand : Cursors.Default;
        }
    }

    internal sealed class ModeList : ThemedListBox
    {
        public event EventHandler<ModeRowEventArgs> FavoriteToggled;

        public static Color HeartColor { get { return Theme.Current.IsDark ? Color.FromArgb(0xFF, 0x5C, 0x7A) : Color.FromArgb(0xE1, 0x1D, 0x48); } }

        protected override Rectangle ActionRect(Rectangle b)
        {
            return new Rectangle(b.Right - Theme.S(52), b.Y, Theme.S(44), b.Height);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            ModeRow row = (ModeRow)Items[e.Index];
            Palette p = Theme.Current;
            Color back;
            DrawRowBackground(e, out back);
            Graphics g = e.Graphics;
            Rectangle b = e.Bounds;
            int cy = b.Y + b.Height / 2;

            Font resFont = row.IsCurrent ? Theme.UiFont(10.5f, FontStyle.Bold) : Theme.SemiBold(10.5f);
            TextRenderer.DrawText(g, DisplayMode.Format(row.Width, row.Height), resFont,
                new Rectangle(b.X + Theme.S(20), b.Y, Theme.S(130), b.Height), p.Text, back,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, DisplayMode.Aspect(row.Width, row.Height), Theme.UiFont(9f),
                new Rectangle(b.X + Theme.S(152), b.Y, Theme.S(60), b.Height), p.TextMuted, back,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int x = b.X + Theme.S(214);
            if (row.IsCurrent) x += Theme.DrawPill(g, L.T("BIEŻĄCA", "CURRENT"), x, cy, p.Accent, p.AccentText) + Theme.S(6);
            if (row.IsNative) x += Theme.DrawPill(g, L.T("NATYWNA", "NATIVE"), x, cy, p.IsDark ? p.Border : p.Hover, p.Text) + Theme.S(6);
            if (row.IsCustom) x += Theme.DrawPill(g, L.T("WŁASNA", "CUSTOM"), x, cy, p.IsDark ? Theme.Blend(p.Card, p.Success, 0.35f) : Theme.Blend(Color.White, p.Success, 0.18f), p.IsDark ? Color.White : p.Success) + Theme.S(6);

            Rectangle heart = ActionRect(b);
            string rates = string.Join("  ·  ", row.Rates) + " Hz";
            TextRenderer.DrawText(g, rates, Theme.UiFont(9f),
                new Rectangle(x, b.Y, heart.X - x - Theme.S(4), b.Height), p.TextMuted, back,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            float hs = Theme.Sf(18);
            DrawHeart(g, new RectangleF(heart.X + (heart.Width - hs) / 2, cy - hs / 2, hs, hs), row.IsFavorite,
                row.IsFavorite ? HeartColor : p.TextMuted);
        }

        public static void DrawHeart(Graphics g, RectangleF r, bool filled, Color color)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = new GraphicsPath())
            {
                float x = r.X, y = r.Y, w = r.Width, h = r.Height;
                path.AddBezier(x + w / 2, y + h * 0.95f, x + w * 0.1f, y + h * 0.65f, x - w * 0.05f, y + h * 0.3f, x + w * 0.22f, y + h * 0.12f);
                path.AddBezier(x + w * 0.22f, y + h * 0.12f, x + w * 0.38f, y + h * 0.02f, x + w * 0.5f, y + h * 0.15f, x + w / 2, y + h * 0.27f);
                path.AddBezier(x + w / 2, y + h * 0.27f, x + w * 0.5f, y + h * 0.15f, x + w * 0.62f, y + h * 0.02f, x + w * 0.78f, y + h * 0.12f);
                path.AddBezier(x + w * 0.78f, y + h * 0.12f, x + w * 1.05f, y + h * 0.3f, x + w * 0.9f, y + h * 0.65f, x + w / 2, y + h * 0.95f);
                path.CloseFigure();
                if (filled)
                {
                    using (SolidBrush b = new SolidBrush(color)) g.FillPath(b, path);
                }
                else
                {
                    using (Pen pen = new Pen(color, Theme.Sf(1.6f))) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, path); }
                }
            }
            g.SmoothingMode = old;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int i = ActionIndexAt(e.Location);
            if (i < 0) return;
            EventHandler<ModeRowEventArgs> h = FavoriteToggled;
            if (h != null) h(this, new ModeRowEventArgs((ModeRow)Items[i]));
        }

        // Dwuklik na serduszku nie powinien zmieniać trybu.
        public bool IsOverAction(Point pt) { return ActionIndexAt(pt) >= 0; }
    }

    internal sealed class ModeRowEventArgs : EventArgs
    {
        public readonly ModeRow Row;
        public ModeRowEventArgs(ModeRow row) { Row = row; }
    }

    internal sealed class CustomRow
    {
        public string Key;
        public int Width, Height;
        public string Status;
        public Color StatusColor;
        public bool IsRemove;      // true: akcja "Usuń", false: "Przywróć"
    }

    internal sealed class CustomList : ThemedListBox
    {
        public event EventHandler<RowActionEventArgs> RowAction;

        protected override Rectangle ActionRect(Rectangle b)
        {
            return new Rectangle(b.Right - Theme.S(110), b.Y, Theme.S(90), b.Height);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            CustomRow row = (CustomRow)Items[e.Index];
            Palette p = Theme.Current;
            Color back;
            DrawRowBackground(e, out back);
            Graphics g = e.Graphics;
            Rectangle b = e.Bounds;
            int cy = b.Y + b.Height / 2;

            TextRenderer.DrawText(g, DisplayMode.Format(row.Width, row.Height), Theme.SemiBold(10.5f),
                new Rectangle(b.X + Theme.S(20), b.Y, Theme.S(130), b.Height), p.Text, back,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, DisplayMode.Aspect(row.Width, row.Height), Theme.UiFont(9f),
                new Rectangle(b.X + Theme.S(152), b.Y, Theme.S(60), b.Height), p.TextMuted, back,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int sx = b.X + Theme.S(214);
            using (SolidBrush dot = new SolidBrush(row.StatusColor))
                g.FillEllipse(dot, sx, cy - Theme.S(4), Theme.S(8), Theme.S(8));
            Rectangle action = ActionRect(b);
            TextRenderer.DrawText(g, row.Status, Theme.UiFont(9f),
                new Rectangle(sx + Theme.S(16), b.Y, action.X - sx - Theme.S(24), b.Height), row.StatusColor, back,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, row.IsRemove ? L.T("Usuń", "Remove") : L.T("Przywróć", "Restore"), Theme.SemiBold(9.5f), action,
                row.IsRemove ? p.Danger : p.Accent, back,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int i = ActionIndexAt(e.Location);
            if (i < 0) return;
            EventHandler<RowActionEventArgs> h = RowAction;
            if (h != null) h(this, new RowActionEventArgs((CustomRow)Items[i]));
        }
    }

    internal sealed class RowActionEventArgs : EventArgs
    {
        public readonly CustomRow Row;
        public RowActionEventArgs(CustomRow row) { Row = row; }
    }
}
