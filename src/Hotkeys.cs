using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ResolutionTray
{
    // Skrót klawiszowy przypisany do rozdzielczości.
    internal sealed class HotkeyBinding
    {
        public const int MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_WIN = 0x8;

        public int Mods;        // MOD_*
        public int Vk;          // kod klawisza (Keys)
        public string Device;   // \\.\DISPLAY1 (gdy brak - ekran główny)
        public int Width, Height, Hz;

        public string Id { get { return Mods + "+" + Vk; } }

        public string Serialize()
        {
            return Mods + "|" + Vk + "|" + (Device ?? "") + "|" + Width + "|" + Height + "|" + Hz;
        }

        public static HotkeyBinding Parse(string s)
        {
            string[] p = s.Split('|');
            if (p.Length != 6) return null;
            HotkeyBinding b = new HotkeyBinding();
            if (!int.TryParse(p[0], out b.Mods) || !int.TryParse(p[1], out b.Vk) ||
                !int.TryParse(p[3], out b.Width) || !int.TryParse(p[4], out b.Height) || !int.TryParse(p[5], out b.Hz)) return null;
            b.Device = p[2].Length > 0 ? p[2] : null;
            return b.Vk > 0 && b.Width > 0 && b.Height > 0 ? b : null;
        }

        public string[] KeyParts { get { return KeyNames(Mods, Vk); } }
        public string KeyText { get { return string.Join(" + ", KeyParts); } }

        public static string[] KeyNames(int mods, int vk)
        {
            List<string> parts = new List<string>();
            if ((mods & MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((mods & MOD_ALT) != 0) parts.Add("Alt");
            if ((mods & MOD_SHIFT) != 0) parts.Add("Shift");
            if ((mods & MOD_WIN) != 0) parts.Add("Win");
            if (vk > 0) parts.Add(KeyName((Keys)vk));
            return parts.ToArray();
        }

        public static string KeyName(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + (int)(k - Keys.NumPad0);
            switch (k)
            {
                case Keys.Oemplus: return "=";
                case Keys.OemMinus: return "-";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.Oemtilde: return "`";
                case Keys.Add: return "Num +";
                case Keys.Subtract: return "Num -";
                case Keys.Multiply: return "Num *";
                case Keys.Divide: return "Num /";
                case Keys.Decimal: return "Num .";
                case Keys.Prior: return "PgUp";
                case Keys.Next: return "PgDn";
                case Keys.Return: return "Enter";
                case Keys.Back: return "Backspace";
                case Keys.Space: return L.T("Spacja", "Space");
                default: return k.ToString();
            }
        }
    }

    // Globalne skróty (RegisterHotKey) - działają w całym systemie, także w grach.
    internal static class HotkeyManager
    {
        private const int WM_HOTKEY = 0x0312;
        private const int MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private sealed class HotkeyWindow : NativeWindow
        {
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_HOTKEY) OnHotkey(m.WParam.ToInt32());
                base.WndProc(ref m);
            }
        }

        private static HotkeyWindow _window;
        private static readonly List<HotkeyBinding> _registered = new List<HotkeyBinding>();
        private static readonly HashSet<string> _failed = new HashSet<string>();
        private static bool _suspended;
        private static bool _overlayFailed;
        private const int OverlayId = 1000;

        public static event Action<HotkeyBinding> Triggered;
        public static event Action OverlayTriggered;

        public static void Init()
        {
            if (_window != null) return;
            _window = new HotkeyWindow();
            _window.CreateHandle(new CreateParams());
            Reload();
        }

        public static void Shutdown()
        {
            UnregisterAll();
            if (_window != null) { _window.DestroyHandle(); _window = null; }
        }

        private static void UnregisterAll()
        {
            if (_window == null) return;
            for (int i = 0; i < _registered.Count; i++) UnregisterHotKey(_window.Handle, i + 1);
            _registered.Clear();
            UnregisterHotKey(_window.Handle, OverlayId);
        }

        // Ponowna rejestracja wszystkich skrótów z ustawień.
        public static void Reload()
        {
            if (_window == null) return;
            UnregisterAll();
            _failed.Clear();
            _overlayFailed = false;
            if (_suspended) return;
            int om, ov;
            AppSettings.GetOverlayHotkey(out om, out ov);
            if (ov != 0 && !RegisterHotKey(_window.Handle, OverlayId, om | MOD_NOREPEAT, ov)) _overlayFailed = true;
            foreach (HotkeyBinding b in AppSettings.Hotkeys)
            {
                _registered.Add(b);
                if (!RegisterHotKey(_window.Handle, _registered.Count, b.Mods | MOD_NOREPEAT, b.Vk)) _failed.Add(b.Id);
            }
        }

        // Na czas wpisywania nowego skrótu (żeby istniejące nie zadziałały).
        public static void Suspend() { if (_suspended) return; _suspended = true; Reload(); }
        public static void Resume() { if (!_suspended) return; _suspended = false; Reload(); }

        public static bool IsActive { get { return _window != null; } }
        public static bool IsFailed(HotkeyBinding b) { return _failed.Contains(b.Id); }
        public static bool IsOverlayFailed { get { return _overlayFailed; } }

        private static void OnHotkey(int id)
        {
            if (id == OverlayId)
            {
                Action o = OverlayTriggered;
                if (o != null) o();
                return;
            }
            if (id < 1 || id > _registered.Count) return;
            Action<HotkeyBinding> h = Triggered;
            if (h != null) h(_registered[id - 1]);
        }
    }

    // Pole do nagrywania skrótu: kliknij i naciśnij kombinację klawiszy.
    internal sealed class HotkeyBox : Control
    {
        [DllImport("user32.dll")] private static extern short GetKeyState(int vk);

        private bool _hovered;
        public int Mods;
        public int Vk;
        public event EventHandler Changed;

        public HotkeyBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = Theme.SemiBold(9.75f);
            Size = new Size(Theme.S(220), Theme.S(38));
        }

        public void Clear()
        {
            Mods = 0; Vk = 0;
            Invalidate();
        }

        private static bool WinDown
        {
            get { return (GetKeyState(0x5B) & 0x8000) != 0 || (GetKeyState(0x5C) & 0x8000) != 0; }
        }

        private int CurrentMods(Keys modifiers)
        {
            int m = 0;
            if ((modifiers & Keys.Control) != 0) m |= HotkeyBinding.MOD_CONTROL;
            if ((modifiers & Keys.Alt) != 0) m |= HotkeyBinding.MOD_ALT;
            if ((modifiers & Keys.Shift) != 0) m |= HotkeyBinding.MOD_SHIFT;
            if (WinDown) m |= HotkeyBinding.MOD_WIN;
            return m;
        }

        protected override bool IsInputKey(Keys keyData) { return true; }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Alt + klawisz trafia jako WM_SYSKEYDOWN - obsłuż go tutaj.
            if (Focused && (msg.Msg == 0x0104 || msg.Msg == 0x0100))
            {
                HandleKey(keyData & Keys.KeyCode, keyData & Keys.Modifiers);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void HandleKey(Keys key, Keys modifiers)
        {
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin)
            {
                Mods = CurrentMods(modifiers);
                Vk = 0;
                Invalidate();
                return;
            }
            if ((key == Keys.Escape || key == Keys.Back || key == Keys.Delete) && modifiers == Keys.None)
            {
                Clear();
                RaiseChanged();
                return;
            }
            Mods = CurrentMods(modifiers);
            Vk = (int)key;
            Invalidate();
            RaiseChanged();
        }

        private void RaiseChanged()
        {
            EventHandler h = Changed;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (Vk == 0) { Mods = CurrentMods(e.Modifiers); Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }
        protected override void OnGotFocus(EventArgs e) { HotkeyManager.Suspend(); Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { HotkeyManager.Resume(); if (Vk == 0) Mods = 0; Invalidate(); base.OnLostFocus(e); }
        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Palette p = Theme.Current;
            Color back = Parent != null ? Parent.BackColor : p.Background;
            g.Clear(back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = Focused ? p.AccentSoft : (_hovered ? p.Hover : p.Card);
            Theme.FillRound(g, fill, r, Theme.S(8));
            Theme.DrawRound(g, Focused ? p.Accent : p.Border, r, Theme.S(8), Focused ? Theme.Sf(1.5f) : 1f);

            string[] parts = HotkeyBinding.KeyNames(Mods, Vk);
            if (parts.Length == 0)
            {
                string hint = Focused ? L.T("Naciśnij kombinację klawiszy…", "Press a key combination…")
                                      : L.T("Kliknij i naciśnij skrót", "Click and press a shortcut");
                TextRenderer.DrawText(g, hint, Theme.UiFont(9.25f), Rectangle.Round(r), p.TextMuted, fill,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            int total = KeyCaps.Measure(g, parts);
            int x = (Width - total) / 2;
            KeyCaps.Draw(g, parts, x, Height / 2, fill);
            if (Vk == 0)
                TextRenderer.DrawText(g, "+ …", Theme.UiFont(9f), new Point(x + total + Theme.S(4), Height / 2 - Theme.S(9)), p.TextMuted, fill);
        }
    }

    // Rysowanie klawiszy w stylu "Ctrl" "Alt" "1".
    internal static class KeyCaps
    {
        private static Font CapFont { get { return Theme.SemiBold(8.75f); } }

        private static bool IsArrow(string s)
        {
            return s == "\u2190" || s == "\u2191" || s == "\u2192" || s == "\u2193";
        }

        private static int CapWidth(Graphics g, string s)
        {
            if (IsArrow(s)) return Theme.S(26);
            return TextRenderer.MeasureText(g, s, CapFont, Size.Empty, TextFormatFlags.NoPadding).Width + Theme.S(16);
        }

        // Strzałki rysowane wektorowo (znak "↑" bywa zastępowany kolorową czcionką emoji).
        private static void DrawArrow(Graphics g, string s, RectangleF r, Color c)
        {
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, l = Theme.Sf(5f), hd = Theme.Sf(3f);
            float angle = s == "\u2192" ? 0 : s == "\u2193" ? 90 : s == "\u2190" ? 180 : 270;
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angle);
            using (Pen pen = new Pen(c, Theme.Sf(1.6f)))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                g.DrawLine(pen, -l, 0, l, 0);
                g.DrawLines(pen, new[] { new PointF(l - hd, -hd), new PointF(l, 0), new PointF(l - hd, hd) });
            }
            g.Restore(st);
        }

        public static int Measure(Graphics g, string[] parts)
        {
            int w = 0;
            foreach (string s in parts)
                w += CapWidth(g, s) + Theme.S(4);
            return Math.Max(0, w - Theme.S(4));
        }

        public static int Draw(Graphics g, string[] parts, int x, int centerY, Color back)
        {
            Palette p = Theme.Current;
            int h = Theme.S(24);
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (string s in parts)
            {
                int w = CapWidth(g, s);
                RectangleF r = new RectangleF(x + 0.5f, centerY - h / 2f + 0.5f, w - 1, h - 1);
                Color fill = p.IsDark ? Theme.Blend(p.Card, Color.White, 0.08f) : Color.White;
                Theme.FillRound(g, fill, r, Theme.S(5));
                Theme.DrawRound(g, p.Border, r, Theme.S(5), 1f);
                using (Pen pen = new Pen(Theme.Blend(p.Border, Color.Black, p.IsDark ? 0.3f : 0.1f), Theme.Sf(1.5f)))
                    g.DrawLine(pen, r.X + Theme.S(4), r.Bottom, r.Right - Theme.S(4), r.Bottom);
                if (IsArrow(s)) DrawArrow(g, s, r, p.Text);
                else TextRenderer.DrawText(g, s, CapFont, Rectangle.Round(r), p.Text, fill,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                x += w + Theme.S(4);
            }
            g.SmoothingMode = old;
            return x;
        }
    }

    // Lista skrótów w oknie.
    internal sealed class HotkeyRow
    {
        public HotkeyBinding Binding;
        public string Target;        // "3440 × 1440 @ 240 Hz"
        public string Monitor;
        public string Status;
        public Color StatusColor;
    }

    internal sealed class HotkeyList : ThemedListBox
    {
        public event EventHandler<HotkeyRowEventArgs> RemoveClicked;

        public HotkeyList() { ItemHeight = Theme.S(54); }

        protected override Rectangle ActionRect(Rectangle b)
        {
            return new Rectangle(b.Right - Theme.S(100), b.Y, Theme.S(84), b.Height);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            HotkeyRow row = (HotkeyRow)Items[e.Index];
            Palette p = Theme.Current;
            Color back;
            DrawRowBackground(e, out back);
            Graphics g = e.Graphics;
            Rectangle b = e.Bounds;
            int cy = b.Y + b.Height / 2;

            int x = KeyCaps.Draw(g, row.Binding.KeyParts, b.X + Theme.S(20), cy, back);
            int arrowX = Math.Max(x + Theme.S(10), b.X + Theme.S(230));
            TextRenderer.DrawText(g, "\u2192", Theme.UiFont(11f), new Rectangle(arrowX, b.Y, Theme.S(24), b.Height), p.TextMuted, back,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int tx = arrowX + Theme.S(30);
            Rectangle action = ActionRect(b);
            TextRenderer.DrawText(g, row.Target, Theme.SemiBold(10.5f), new Rectangle(tx, b.Y + Theme.S(8), action.X - tx, Theme.S(22)), p.Text, back,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            string sub = row.Monitor + "   \u00B7   ";
            int subW = TextRenderer.MeasureText(g, sub, Theme.UiFont(8.75f), Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(g, sub, Theme.UiFont(8.75f), new Point(tx, b.Y + Theme.S(30)), p.TextMuted, back, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, row.Status, Theme.SemiBold(8.75f), new Point(tx + subW, b.Y + Theme.S(30)), row.StatusColor, back, TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, L.T("Usuń", "Remove"), Theme.SemiBold(9.5f), action, p.Danger, back,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            int i = ActionIndexAt(e.Location);
            if (i < 0) return;
            EventHandler<HotkeyRowEventArgs> h = RemoveClicked;
            if (h != null) h(this, new HotkeyRowEventArgs((HotkeyRow)Items[i]));
        }
    }

    internal sealed class HotkeyRowEventArgs : EventArgs
    {
        public readonly HotkeyRow Row;
        public HotkeyRowEventArgs(HotkeyRow row) { Row = row; }
    }

    // Lista rozwijana w kolorach motywu.
    internal sealed class ThemedCombo : ComboBox
    {
        public ThemedCombo()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            FlatStyle = FlatStyle.Flat;
            Font = Theme.UiFont(9.75f);
            ItemHeight = Theme.S(26);
            BackColor = Theme.Current.Card;
            ForeColor = Theme.Current.Text;
            Height = Theme.S(34);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Palette p = Theme.Current;
            bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            Color back = selected ? p.Hover : p.Card;
            using (SolidBrush b = new SolidBrush(back)) e.Graphics.FillRectangle(b, e.Bounds);
            if (e.Index >= 0)
                TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font,
                    new Rectangle(e.Bounds.X + Theme.S(8), e.Bounds.Y, e.Bounds.Width - Theme.S(8), e.Bounds.Height), p.Text, back,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ThemeScrollbars(this);
        }
    }

    // Element listy rozwijanej z dowolną wartością.
    internal sealed class ComboItem
    {
        public readonly string Text;
        public readonly object Value;
        public ComboItem(string text, object value) { Text = text; Value = value; }
        public override string ToString() { return Text; }
    }
}
