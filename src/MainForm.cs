using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ResolutionTray
{
    // Okno główne: menu boczne i ekrany (monitory, własne rozdzielczości, opcje, info, pomoc).
    internal sealed partial class MainForm : Form
    {
        public enum Page { Displays, Custom, Options, Info, Help, Hotkeys, Hardware }

        private static int S(int px) { return Theme.S(px); }

        private Page _page = Page.Displays;
        private List<DisplayInfo> _displays = new List<DisplayInfo>();
        private string _device;          // wybrany ekran
        private string _rowKey;          // wybrana rozdzielczość na liście
        private int _hz;                 // wybrane odświeżanie
        private bool _changing;          // trwa zmiana trybu
        private bool _working;           // trwa operacja z uprawnieniami administratora
        private string _customMessage;
        private Color _customMessageColor;

        // ekran "Monitory"
        private ModeList _modeList;
        private FlowLayoutPanel _hzFlow;
        private Label _status;
        private FlatButton _apply;

        // ekran "Własne rozdzielczości"
        private TextBox _wBox, _hBox;

        private readonly Icon _bigIcon = TrayApp.LoadAppIcon(new Size(64, 64));

        public const string RepoUrl = "https://github.com/rideee/ResolutionTray";

        public static string Version
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return v.Major + "." + v.Minor + "." + v.Build;
            }
        }

        private static string DataFolder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ResolutionTray"); }
        }

        private static string BackupPath
        {
            get { return Path.Combine(DataFolder, "NV_Modes_backup.txt"); }
        }

        public MainForm()
        {
            Text = AppInfo.Name;
            Icon = TrayApp.LoadAppIcon(new Size(32, 32));
            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.UiFont(9.75f);
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(S(1300), S(920));
            MinimumSize = new Size(S(1160), S(740));
            DoubleBuffered = true;

            LoadData();
            BuildUi();

            Theme.Changed += OnThemeChanged;
            L.Changed += OnLanguageChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        public void ShowPage(Page page)
        {
            _page = page;
            if (IsHandleCreated) Later(BuildUi);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(this);
        }

        // WS_EX_COMPOSITED: Windows rysuje całe okno ze wszystkimi kontrolkami do jednego bufora
        // i pokazuje gotową klatkę - bez migotania i rozjeżdżania przy zmianie rozmiaru.
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000;
                return cp;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Theme.Changed -= OnThemeChanged;
            L.Changed -= OnLanguageChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _bigIcon.Dispose();
            base.Dispose(disposing);
        }

        private void Later(MethodInvoker action)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(action); } catch { }
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            Later(delegate { Theme.StyleWindow(this); BuildUi(); });
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            Later(RefreshAll);
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (_changing) return;
            Later(RefreshAll);
        }

        private void RefreshAll()
        {
            LoadData();
            BuildUi();
        }

        private void LoadData()
        {
            _displays = DisplayManager.GetDisplays();
            if (_device == null || !_displays.Any(d => d.DeviceName == _device))
            {
                DisplayInfo primary = _displays.FirstOrDefault(d => d.IsPrimary) ?? _displays.FirstOrDefault();
                _device = primary != null ? primary.DeviceName : null;
                _rowKey = null;
            }
        }

        private DisplayInfo Selected
        {
            get { return _displays.FirstOrDefault(d => d.DeviceName == _device); }
        }

        // Dokłada kontrolki od góry do dołu (Dock=Top) i jedną wypełniającą resztę.
        private static void Stack(Control parent, Control fill, params Control[] topToBottom)
        {
            if (fill != null) { fill.Dock = DockStyle.Fill; parent.Controls.Add(fill); }
            for (int i = topToBottom.Length - 1; i >= 0; i--)
            {
                topToBottom[i].Dock = DockStyle.Top;
                parent.Controls.Add(topToBottom[i]);
            }
        }

        private static Label MakeLabel(string text, Font font, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = font;
            l.ForeColor = color;
            l.AutoSize = false;
            l.AutoEllipsis = true;
            return l;
        }

        private static Panel Spacer(int height, Color back)
        {
            Panel p = new BufferedPanel();
            p.Height = height;
            p.BackColor = back;
            return p;
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(url); } catch { }
        }

        // ================================================================== Szkielet okna

        private void BuildUi()
        {
            Palette p = Theme.Current;
            SuspendLayout();
            List<Control> old = Controls.Cast<Control>().ToList();
            Controls.Clear();
            foreach (Control c in old) c.Dispose();
            _modeList = null; _hzFlow = null; _status = null; _apply = null; _wBox = _hBox = null;

            BackColor = p.Background;
            ForeColor = p.Text;

            Control content = BuildContent();
            Control nav = BuildNav();
            Controls.Add(content);
            Controls.Add(nav);
            ResumeLayout(true);
        }

        private Control BuildNav()
        {
            Palette p = Theme.Current;
            Panel nav = new BufferedPanel();
            nav.Dock = DockStyle.Left;
            nav.Width = S(298);
            nav.BackColor = p.Surface;
            string gpu = string.Join(", ", _displays.Select(d => d.AdapterName).Distinct());
            nav.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawIcon(_bigIcon, new Rectangle(S(20), S(22), S(36), S(36)));
                TextRenderer.DrawText(g, AppInfo.Name, Theme.SemiBold(11.25f), new Point(S(64), S(20)), p.Text, p.Surface);
                TextRenderer.DrawText(g, "v" + Version, Theme.UiFont(8.5f), new Point(S(65), S(43)), p.TextMuted, p.Surface);
                using (Pen pen = new Pen(p.Border)) g.DrawLine(pen, nav.Width - 1, 0, nav.Width - 1, nav.Height);
                TextRenderer.DrawText(g, gpu, Theme.UiFont(8.25f),
                    new Rectangle(S(20), nav.Height - S(44), nav.Width - S(40), S(30)), p.TextMuted, p.Surface,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            };

            int y = S(88);
            AddNavItem(nav, L.T("Monitory", "Displays"), NavIcon.Displays, Page.Displays, ref y);
            AddNavItem(nav, L.T("Skróty klawiszowe", "Hotkeys"), NavIcon.Hotkeys, Page.Hotkeys, ref y);
            AddNavItem(nav, L.T("Własne rozdzielczości", "Custom resolutions"), NavIcon.Custom, Page.Custom, ref y).Badge = "NVIDIA";
            AddNavItem(nav, L.T("Sprzęt", "Hardware"), NavIcon.Hardware, Page.Hardware, ref y);
            y += S(14);
            AddNavItem(nav, L.T("Opcje", "Options"), NavIcon.Options, Page.Options, ref y);
            AddNavItem(nav, L.T("Info", "About"), NavIcon.Info, Page.Info, ref y);
            AddNavItem(nav, L.T("Pomoc", "Help"), NavIcon.Help, Page.Help, ref y);
            return nav;
        }

        private NavItem AddNavItem(Control nav, string text, NavIcon icon, Page page, ref int y)
        {
            NavItem item = new NavItem(text, icon);
            item.Location = new Point(S(20), y);
            item.Selected = _page == page;
            item.Click += delegate { if (_page != page) { _page = page; Later(BuildUi); } };
            nav.Controls.Add(item);
            y += item.Height + S(4);
            return item;
        }

        private Control BuildContent()
        {
            Palette p = Theme.Current;
            Panel content = new BufferedPanel();
            content.Dock = DockStyle.Fill;
            content.BackColor = p.Background;
            content.Padding = new Padding(S(28), S(20), S(28), S(24));

            string title, subtitle, badge = null;
            Control body;
            switch (_page)
            {
                case Page.Custom:
                    title = L.T("Własne rozdzielczości", "Custom resolutions");
                    subtitle = L.T("Tylko karty graficzne NVIDIA  \u00B7  dodaj rozdzielczości, których sterownik nie ma na swojej liście",
                                   "NVIDIA graphics cards only  \u00B7  add resolutions that are not on the driver's list");
                    badge = L.T("TYLKO NVIDIA", "NVIDIA ONLY");
                    body = Surface(BuildCustomPage());
                    break;
                case Page.Hotkeys:
                    title = L.T("Skróty klawiszowe", "Hotkeys");
                    subtitle = L.T("Zmieniaj rozdzielczość jedną kombinacją klawiszy, z dowolnego miejsca", "Change the resolution with one key combination, from anywhere");
                    body = Surface(BuildHotkeysPage());
                    break;
                case Page.Hardware:
                    title = L.T("Sprzęt", "Hardware");
                    subtitle = L.T("Szczegóły monitorów, karty graficznej i systemu", "Details of your displays, graphics card and system");
                    body = BuildHardwarePage();
                    break;
                case Page.Options:
                    title = L.T("Opcje", "Options");
                    subtitle = L.T("Wygląd, język i zachowanie aplikacji", "Appearance, language and behavior");
                    body = BuildOptionsPage();
                    break;
                case Page.Info:
                    title = L.T("Info", "About");
                    subtitle = L.T("Do czego służy " + AppInfo.Name + " i jak działa", "What " + AppInfo.Name + " is for and how it works");
                    body = BuildInfoPage();
                    break;
                case Page.Help:
                    title = L.T("Pomoc", "Help");
                    subtitle = L.T("Wskazówki, jak korzystać z aplikacji", "Tips on how to use the app");
                    body = BuildHelpPage();
                    break;
                default:
                    title = L.T("Monitory", "Displays");
                    subtitle = L.T("Rozdzielczość i odświeżanie Twoich ekranów", "Resolution and refresh rate of your displays");
                    body = BuildDisplaysPage();
                    break;
            }

            Panel header = new BufferedPanel();
            header.Height = S(72);
            header.BackColor = p.Background;
            header.Paint += (s, e) =>
            {
                TextRenderer.DrawText(e.Graphics, title, Theme.SemiBold(17f), new Point(-S(2), 0), p.Text, p.Background);
                if (badge != null)
                {
                    int tw = TextRenderer.MeasureText(e.Graphics, title, Theme.SemiBold(17f), Size.Empty, TextFormatFlags.NoPadding).Width;
                    Theme.DrawPill(e.Graphics, badge, tw + S(14), S(18), NavItem.NvidiaGreen, Color.Black);
                }
                TextRenderer.DrawText(e.Graphics, subtitle, Theme.UiFont(9.5f), new Point(0, S(38)), p.TextMuted, p.Background);
            };

            Stack(content, body, header);
            return content;
        }

        private static RoundedPanel Surface(Control inner)
        {
            Palette p = Theme.Current;
            RoundedPanel surface = new RoundedPanel(p.Surface);
            surface.BorderColor = p.Border;
            surface.Radius = S(14);
            surface.Padding = new Padding(S(20), S(16), S(20), S(18));
            inner.Dock = DockStyle.Fill;
            surface.Controls.Add(inner);
            return surface;
        }

        // Przewijany panel ze stosem kart (Opcje, Info, Pomoc).
        private static Panel ScrollStack(params Control[] cards)
        {
            Palette p = Theme.Current;
            Panel scroll = new BufferedPanel();
            scroll.AutoScroll = true;
            scroll.BackColor = p.Background;
            scroll.Padding = new Padding(0, 0, S(8), 0);
            scroll.HandleCreated += delegate
            {
                Theme.ThemeScrollbars(scroll);
                // Zawsze zaczynaj od góry strony.
                scroll.BeginInvoke((MethodInvoker)delegate { scroll.AutoScrollPosition = new Point(0, 0); });
            };
            List<Control> list = new List<Control>();
            foreach (Control c in cards)
            {
                list.Add(c);
                list.Add(Spacer(S(14), p.Background));
            }
            Stack(scroll, null, list.ToArray());
            return scroll;
        }

        // ================================================================== Ekran: monitory

        private Control BuildDisplaysPage()
        {
            Palette p = Theme.Current;
            Panel page = new BufferedPanel();
            page.BackColor = p.Background;

            Panel left = new BufferedPanel();
            left.Dock = DockStyle.Left;
            left.Width = S(320);
            left.BackColor = p.Background;
            left.Padding = new Padding(0, 0, S(16), 0);

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
            flow.AutoScroll = true;
            flow.BackColor = p.Background;
            flow.HandleCreated += delegate { Theme.ThemeScrollbars(flow); };

            SectionHeader monHdr = new SectionHeader(L.T("MONITORY", "DISPLAYS"),
                L.Count(_displays.Count, "wykryty", "wykryte", "wykrytych", "detected", "detected"));
            monHdr.Width = S(288);
            monHdr.Margin = new Padding(0, 0, 0, S(4));
            flow.Controls.Add(monHdr);

            foreach (DisplayInfo d in _displays)
            {
                MonitorCard card = new MonitorCard(d);
                card.Selected = d.DeviceName == _device;
                card.Margin = new Padding(0, 0, 0, S(10));
                string dev = d.DeviceName;
                card.Click += delegate
                {
                    if (_device == dev) return;
                    _device = dev;
                    _rowKey = null;
                    Later(BuildUi);
                };
                flow.Controls.Add(card);
            }
            left.Controls.Add(flow);

            Control surface = Surface(BuildModesPanel());
            surface.Dock = DockStyle.Fill;
            page.Controls.Add(surface);
            page.Controls.Add(left);
            return page;
        }

        private Control BuildModesPanel()
        {
            Palette p = Theme.Current;
            Panel panel = new BufferedPanel();
            panel.BackColor = p.Surface;

            DisplayInfo d = Selected;
            if (d == null)
            {
                Label none = MakeLabel(L.T("Nie wykryto żadnego monitora.", "No display detected."), Theme.UiFont(10f), p.TextMuted);
                none.TextAlign = ContentAlignment.MiddleCenter;
                none.Dock = DockStyle.Fill;
                panel.Controls.Add(none);
                return panel;
            }

            bool gpu = AppSettings.GpuScaling;
            List<ResolutionOption> options = DisplayManager.Options(d, gpu);
            HashSet<string> favorites = new HashSet<string>(AppSettings.Favorites);
            HashSet<string> custom = new HashSet<string>(AppSettings.CustomResolutions);

            InfoPanel info = new InfoPanel();
            info.Title = d.MonitorName;
            info.Subtitle = L.T("Ekran ", "Display ") + d.Number + (d.IsPrimary ? " \u00B7 " + L.T("główny", "primary") : "") +
                            " \u00B7 " + d.AdapterName + " \u00B7 " + d.DeviceName.Replace(@"\\.\", "");
            string signal = d.SignalWidth > 0
                ? DisplayMode.Format(d.SignalWidth, d.SignalHeight) + " @ " +
                  (d.ExactRefresh > 0 ? d.ExactRefresh.ToString("0.00", CultureInfo.CurrentCulture) : d.Current.Frequency.ToString()) + " Hz"
                : "\u2014";
            info.Items.Add(new KeyValuePair<string, string>(L.T("Rozdzielczość pulpitu", "Desktop resolution"),
                d.Current.ResolutionText + "  \u00B7  " + DisplayMode.Aspect(d.Current.Width, d.Current.Height)));
            info.Items.Add(new KeyValuePair<string, string>(L.T("Sygnał do monitora", "Signal to monitor"), signal));
            info.Items.Add(new KeyValuePair<string, string>(L.T("Natywna rozdzielczość", "Native resolution"),
                d.Native.ResolutionText + "  \u00B7  " + DisplayMode.Aspect(d.Native.Width, d.Native.Height)));
            info.Items.Add(new KeyValuePair<string, string>(L.T("Złącze", "Connection"), d.Connection));
            info.Items.Add(new KeyValuePair<string, string>(L.T("Skalowanie obrazu", "Image scaling"), d.ScalingText));
            info.Items.Add(new KeyValuePair<string, string>(L.T("Skalowanie Windows (DPI)", "Windows scaling (DPI)"), d.ScalePercent + "%"));
            info.Items.Add(new KeyValuePair<string, string>(L.T("Orientacja", "Orientation"), d.OrientationText));
            info.Items.Add(new KeyValuePair<string, string>(L.T("Pozycja na pulpicie", "Desktop position"), d.Bounds.X + ", " + d.Bounds.Y));
            info.Items.Add(new KeyValuePair<string, string>(L.T("Dostępne rozdzielczości", "Available resolutions"),
                L.Count(options.Count, "rozdzielczość", "rozdzielczości", "rozdzielczości", "resolution", "resolutions") +
                ""));

            SectionHeader resHdr = new SectionHeader(L.T("ROZDZIELCZOŚĆ PULPITU", "DESKTOP RESOLUTION"),
                L.T("\u2665 = ulubione w menu traya  \u00B7  dwuklik = zastosuj", "\u2665 = favorite in the tray menu  \u00B7  double-click = apply"));
            resHdr.Height = S(48);

            RoundedPanel listHost = new RoundedPanel(p.Card);
            listHost.BorderColor = p.Border;
            listHost.Padding = new Padding(S(4));
            _modeList = new ModeList();
            _modeList.Dock = DockStyle.Fill;
            listHost.Controls.Add(_modeList);

            foreach (ResolutionOption o in options)
            {
                ModeRow row = new ModeRow();
                row.Width = o.Width;
                row.Height = o.Height;
                row.Rates = o.Rates;
                row.IsCurrent = o.Width == d.Current.Width && o.Height == d.Current.Height;
                row.IsNative = o.Width == d.Native.Width && o.Height == d.Native.Height;
                row.IsCustom = custom.Contains(row.Key);
                row.IsFavorite = favorites.Contains(row.Key);
                _modeList.Items.Add(row);
            }

            // stopka: odświeżanie + przycisk
            Panel footer = new BufferedPanel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = S(150);
            footer.BackColor = p.Surface;

            SectionHeader hzHdr = new SectionHeader(L.T("CZĘSTOTLIWOŚĆ ODŚWIEŻANIA", "REFRESH RATE"),
                gpu ? L.T("Monitor zawsze dostaje ", "The monitor always receives ") + d.Native.ResolutionText
                    : L.T("Dla wybranej rozdzielczości", "For the selected resolution"));
            hzHdr.Height = S(48);
            _hzFlow = new FlowLayoutPanel();
            _hzFlow.Height = S(40);
            _hzFlow.BackColor = p.Surface;
            _hzFlow.WrapContents = false;

            Panel bar = new BufferedPanel();
            bar.Height = S(62);
            bar.BackColor = p.Surface;
            bar.Padding = new Padding(0, S(20), 0, 0);
            _status = MakeLabel("", Theme.SemiBold(10f), p.TextMuted);
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.Dock = DockStyle.Fill;
            _apply = new FlatButton(L.T("Zastosuj", "Apply"), true);
            _apply.Width = Math.Max(_apply.Width, S(140));
            _apply.Dock = DockStyle.Right;
            _apply.Click += delegate { ApplySelected(); };
            bar.Controls.Add(_status);
            bar.Controls.Add(_apply);

            Stack(footer, null, hzHdr, _hzFlow, bar);

            Stack(panel, listHost, info, resHdr);
            panel.Controls.Add(footer);

            // zaznaczenie
            int sel = -1;
            for (int i = 0; i < _modeList.Items.Count; i++)
            {
                ModeRow r = (ModeRow)_modeList.Items[i];
                if (_rowKey != null ? r.Key == _rowKey : r.IsCurrent) { sel = i; break; }
            }
            if (sel < 0 && _modeList.Items.Count > 0) sel = 0;
            if (_rowKey == null) _hz = d.Current.Frequency;
            _modeList.SelectedIndexChanged += delegate { OnRowSelected(); };
            _modeList.DoubleClick += delegate
            {
                if (!_modeList.IsOverAction(_modeList.PointToClient(Cursor.Position))) ApplySelected();
            };
            _modeList.FavoriteToggled += (s, e) =>
            {
                e.Row.IsFavorite = AppSettings.ToggleFavorite(e.Row.Key);
                _modeList.Invalidate();
            };
            if (sel >= 0) _modeList.SelectedIndex = sel;
            else OnRowSelected();
            return panel;
        }

        private ModeRow SelectedRow
        {
            get { return _modeList == null ? null : _modeList.SelectedItem as ModeRow; }
        }

        private void OnRowSelected()
        {
            ModeRow row = SelectedRow;
            DisplayInfo d = Selected;
            if (row == null || d == null) { UpdateApplyState(); return; }
            _rowKey = row.Key;
            if (!row.Rates.Contains(_hz))
                _hz = row.Rates.Contains(d.Current.Frequency) ? d.Current.Frequency : row.Rates.Max();
            BuildHzChips(row);
            UpdateApplyState();
        }

        private void BuildHzChips(ModeRow row)
        {
            _hzFlow.SuspendLayout();
            List<Control> old = _hzFlow.Controls.Cast<Control>().ToList();
            _hzFlow.Controls.Clear();
            foreach (Control c in old) c.Dispose();
            foreach (int rate in row.Rates)
            {
                Chip chip = new Chip(rate + " Hz", rate);
                chip.Width = Math.Max(chip.Width, S(84));
                chip.Margin = new Padding(0, 0, S(8), 0);
                chip.Selected = rate == _hz;
                int r = rate;
                chip.Click += delegate
                {
                    _hz = r;
                    foreach (Control c in _hzFlow.Controls)
                    {
                        Chip ch = c as Chip;
                        if (ch != null) ch.Selected = (int)ch.Value == _hz;
                    }
                    UpdateApplyState();
                };
                _hzFlow.Controls.Add(chip);
            }
            _hzFlow.ResumeLayout();
        }

        private void UpdateApplyState()
        {
            if (_status == null || _apply == null) return;
            Palette p = Theme.Current;
            ModeRow row = SelectedRow;
            DisplayInfo d = Selected;
            if (row == null || d == null)
            {
                _status.Text = "";
                _apply.Enabled = false;
                return;
            }
            DisplayMode target = new DisplayMode(row.Width, row.Height, _hz);
            bool gpu = AppSettings.GpuScaling;
            if (target.SameAs(d.Current))
            {
                _status.Text = "\u2713  " + L.T("To jest bieżący tryb tego ekranu", "This is the current mode of this display");
                _status.ForeColor = p.TextMuted;
                _apply.Enabled = false;
            }
            else
            {
                _status.Text = L.T("Zostanie ustawione:  ", "Will be set:  ") + target.FullText +
                    (gpu && !target.SameResolution(d.Native)
                        ? "   (" + L.T("sygnał ", "signal ") + d.Native.ResolutionText + " @ " + _hz + " Hz)" : "");
                _status.ForeColor = p.Text;
                _apply.Enabled = true;
            }
        }

        private void ApplySelected()
        {
            ModeRow row = SelectedRow;
            DisplayInfo d = Selected;
            if (row == null || d == null || _changing) return;
            if (_apply != null && !_apply.Enabled) return;

            _changing = true;
            try { ModeChanger.Change(this, d, row.Width, row.Height, _hz); }
            finally { _changing = false; }
            Later(RefreshAll);
        }

        // ================================================================== Ekran: opcje

        private Control BuildOptionsPage()
        {
            Palette p = Theme.Current;
            int favCount = AppSettings.Favorites.Count;

            Control appearance = OptionSection(L.T("Wygląd", "Appearance"),
                OptionRow(L.T("Motyw", "Theme"), L.T("Kolory okna, okien dialogowych i menu w trayu", "Colors of the window, dialogs and tray menu"),
                    ChipGroup(new[] { L.T("Ciemny", "Dark"), L.T("Jasny", "Light"), L.T("Systemowy", "System") },
                        new object[] { ThemeMode.Dark, ThemeMode.Light, ThemeMode.System }, Theme.Mode, true,
                        v => Theme.SetMode((ThemeMode)v))),
                OptionRow(L.T("Język", "Language"), L.T("Systemowy wybiera polski albo angielski według Windows", "System picks Polish or English based on Windows"),
                    ChipGroup(new[] { "Polski", "English", L.T("Systemowy", "System") },
                        new object[] { Language.Polish, Language.English, Language.System }, L.Setting, true,
                        v => L.Set((Language)v))));

            Control changing = OptionSection(L.T("Zmiana rozdzielczości", "Changing resolution"),
                OptionRow(L.T("Zawsze natywny sygnał", "Always native signal"),
                    L.T("Monitor dostaje cały czas natywny tryb, a karta skaluje obraz. Każda rozdzielczość ma pełne odświeżanie.",
                        "The monitor always receives its native mode and the graphics card scales the image. Every resolution gets the full refresh rate."),
                    Toggle(AppSettings.GpuScaling, v => { AppSettings.GpuScaling = v; _rowKey = null; Later(BuildUi); })),
                OptionRow(L.T("Skalowanie obrazu", "Image scaling"),
                    L.T("Jak obraz pulpitu jest dopasowany do ekranu przy natywnym sygnale", "How the desktop image fits the screen with the native signal"),
                    ChipGroup(new[] { L.T("Proporcje", "Aspect"), L.T("Rozciągnij", "Stretch"), L.T("Środek", "Center") },
                        new object[] { NativeMethods.DISPLAYCONFIG_SCALING_ASPECTRATIOCENTEREDMAX, NativeMethods.DISPLAYCONFIG_SCALING_STRETCHED,
                                       NativeMethods.DISPLAYCONFIG_SCALING_CENTERED },
                        AppSettings.ScalingMode, AppSettings.GpuScaling,
                        v => Later(delegate
                        {
                            _changing = true;
                            try { ModeChanger.SetScaling(this, (uint)v); }
                            finally { _changing = false; }
                            RefreshAll();
                        }))),
                OptionRow(L.T("Pytaj o potwierdzenie zmian", "Ask to confirm changes"),
                    L.T("Bez odpowiedzi poprzedni tryb wraca sam - ochrona przed czarnym ekranem", "Without an answer the previous mode returns - protects against a black screen"),
                    Toggle(AppSettings.AskConfirmation, v => { AppSettings.AskConfirmation = v; Later(BuildUi); })),
                OptionRow(L.T("Czas na potwierdzenie", "Time to confirm"),
                    L.T("Po tym czasie poprzedni tryb wraca automatycznie", "After this time the previous mode comes back automatically"),
                    ChipGroup(new[] { "10 s", "15 s", "30 s" }, new object[] { 10, 15, 30 }, AppSettings.ConfirmSeconds, AppSettings.AskConfirmation,
                        v => { AppSettings.ConfirmSeconds = (int)v; Later(BuildUi); })));

            FlatButton clearFav = new FlatButton(L.T("Wyczyść", "Clear") + " (" + favCount + ")", false);
            clearFav.Enabled = favCount > 0;
            clearFav.Click += delegate { AppSettings.Favorites = new List<string>(); Later(BuildUi); };

            Control tray = OptionSection(L.T("Menu w trayu", "Tray menu"),
                OptionRow(L.T("Tylko ulubione w menu", "Only favorites in the menu"),
                    L.T("Gdy masz ulubione, menu pokazuje tylko je i natywną rozdzielczość (resztę w podmenu)",
                        "When you have favorites, the menu shows only them and the native resolution (the rest in a submenu)"),
                    Toggle(AppSettings.TrayFavoritesOnly, v => AppSettings.TrayFavoritesOnly = v)),
                OptionRow(L.T("Ulubione rozdzielczości", "Favorite resolutions"),
                    favCount > 0
                        ? string.Join(", ", AppSettings.Favorites.Select(Pretty))
                        : L.T("Brak - dodaj je serduszkiem na liście w sekcji Monitory", "None - add them with the heart in the Displays list"),
                    clearFav));

            FlatButton winSettings = new FlatButton(L.T("Otwórz", "Open"), false);
            winSettings.Click += delegate { OpenUrl("ms-settings:display"); };
            FlatButton folder = new FlatButton(L.T("Otwórz folder", "Open folder"), false);
            folder.Click += delegate
            {
                try { Directory.CreateDirectory(DataFolder); Process.Start("explorer.exe", "\"" + DataFolder + "\""); } catch { }
            };

            Control system = OptionSection(L.T("System", "System"),
                OptionRow(L.T("Uruchamiaj razem z Windows", "Start with Windows"),
                    L.T("Po starcie systemu aplikacja trafia od razu do traya", "After Windows starts, the app goes straight to the tray"),
                    Toggle(AppSettings.AutoStart, v =>
                    {
                        try { AppSettings.AutoStart = v; }
                        catch (Exception ex) { ThemedDialog.Info(this, L.T("Autostart", "Autostart"), ex.Message); }
                    })),
                OptionRow(L.T("Ustawienia ekranu Windows", "Windows display settings"),
                    L.T("Systemowe ustawienia ekranów, HDR i skalowania", "System settings for displays, HDR and scaling"), winSettings),
                OptionRow(L.T("Folder aplikacji", "App folder"),
                    L.T("Kopia zapasowa listy trybów sterownika: ", "Backup of the driver mode list: ") + DataFolder, folder));

            return ScrollStack(appearance, changing, tray, system, BuildConfigSection());
        }

        private RoundedPanel OptionSection(string title, params Control[] rows)
        {
            Palette p = Theme.Current;
            RoundedPanel card = new RoundedPanel(p.Card);
            card.BorderColor = p.Border;
            card.Padding = new Padding(S(22), S(14), S(22), S(6));
            card.Width = S(900);

            Label header = MakeLabel(title, Theme.SemiBold(11.5f), p.Text);
            header.Height = S(36);
            header.TextAlign = ContentAlignment.MiddleLeft;

            List<Control> all = new List<Control> { header };
            int h = header.Height;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].Tag = i == 0 ? null : "line";
                all.Add(rows[i]);
                h += rows[i].Height;
            }
            Stack(card, null, all.ToArray());
            card.Height = h + card.Padding.Vertical;
            return card;
        }

        private Panel OptionRow(string title, string description, Control control)
        {
            Palette p = Theme.Current;
            Panel row = new BufferedPanel();
            row.BackColor = p.Card;
            row.Size = new Size(S(856), S(72));
            row.Paint += (s, e) =>
            {
                if (row.Tag == null) return;
                using (Pen pen = new Pen(Theme.Blend(p.Card, p.Border, 0.7f)))
                    e.Graphics.DrawLine(pen, 0, 0, row.Width, 0);
            };

            Label t = MakeLabel(title, Theme.SemiBold(10f), p.Text);
            Label d = MakeLabel(description, Theme.UiFont(8.75f), p.TextMuted);
            row.Controls.Add(control);
            row.Controls.Add(t);
            row.Controls.Add(d);

            // Układ ręczny: kontrolka przy prawej krawędzi, tekst w pozostałym miejscu.
            EventHandler layout = delegate
            {
                control.Location = new Point(Math.Max(0, row.Width - control.Width), (row.Height - control.Height) / 2);
                int textW = Math.Max(0, row.Width - control.Width - S(24));
                t.SetBounds(0, S(14), textW, S(22));
                d.SetBounds(0, S(38), textW, S(20));
            };
            row.Resize += layout;
            layout(null, EventArgs.Empty);
            return row;
        }

        private static Control Toggle(bool value, Action<bool> onChange)
        {
            ToggleSwitch t = new ToggleSwitch();
            t.Checked = value;
            t.CheckedChanged += delegate { onChange(t.Checked); };
            return t;
        }

        private static Control ChipGroup(string[] names, object[] values, object selected, bool enabled, Action<object> onSelect)
        {
            Palette p = Theme.Current;
            Panel group = new BufferedPanel();
            group.BackColor = p.Card;
            int x = 0, gap = S(6);
            foreach (int i in Enumerable.Range(0, names.Length))
            {
                Chip chip = new Chip(names[i], values[i]);
                chip.Font = Theme.SemiBold(9f);
                chip.Width = Math.Max(chip.Width, S(96));
                chip.Location = new Point(x, 0);
                chip.Selected = values[i].Equals(selected);
                chip.Enabled = enabled;
                object v = values[i];
                chip.Click += delegate { if (!v.Equals(selected)) onSelect(v); };
                group.Controls.Add(chip);
                x += chip.Width + gap;
            }
            group.Size = new Size(x - gap, S(34));
            return group;
        }

        // ================================================================== Ekrany: info i pomoc

        // Karta z tytułem i tekstem; wysokość dopasowuje się do szerokości.
        private static RoundedPanel ArticleCard(string title, string text, Control extra)
        {
            Palette p = Theme.Current;
            RoundedPanel card = new RoundedPanel(p.Card);
            card.BorderColor = p.Border;
            card.Padding = new Padding(S(22), S(16), S(22), S(18));
            card.Width = S(900);

            Label header = MakeLabel(title, Theme.SemiBold(11.5f), p.Text);
            header.Height = S(32);
            TextBlock tb = new TextBlock(text, Theme.UiFont(9.75f), Theme.Blend(p.Text, p.TextMuted, 0.35f));
            Panel gap = Spacer(extra != null ? S(10) : 0, p.Card);
            if (extra != null) extra.Height = Math.Max(extra.Height, S(26));

            if (extra != null) Stack(card, null, header, tb, gap, extra);
            else Stack(card, null, header, tb);

            EventHandler fit = delegate
            {
                card.Height = header.Height + tb.Height + gap.Height + (extra != null ? extra.Height : 0) + card.Padding.Vertical;
            };
            tb.SizeChanged += fit;
            fit(null, EventArgs.Empty);
            return card;
        }

        private Control BuildInfoPage()
        {
            string gpu = string.Join(", ", _displays.Select(d => d.AdapterName).Distinct());
            string monitors = string.Join(", ", _displays.Select(d => d.MonitorName + " (" + d.Native.ResolutionText + ")"));

            LinkText repo = new LinkText("github.com/rideee/ResolutionTray  \u2197");
            repo.Click += delegate { OpenUrl(RepoUrl); };
            LinkText changes = new LinkText(L.T("Lista zmian i plany  \u2197", "Changelog and roadmap  \u2197"));
            changes.Click += delegate { OpenUrl(RepoUrl + (L.IsPolish ? "/blob/main/CHANGELOG.pl.md" : "/blob/main/CHANGELOG.md")); };
            FlowLayoutPanel links = new FlowLayoutPanel();
            links.BackColor = Theme.Current.Card;
            links.WrapContents = false;
            links.Height = S(26);
            repo.Margin = new Padding(0, 0, S(24), 0);
            changes.Margin = Padding.Empty;
            links.Controls.Add(repo);
            links.Controls.Add(changes);

            return ScrollStack(
                ArticleCard(AppInfo.Name + " " + Version,
                    L.T("Menedżer ekranów działający w zasobniku systemowym: szybka zmiana rozdzielczości i częstotliwości odświeżania, zawsze z pełnym odświeżaniem monitora. " +
                        "Wystarczy prawy klik na ikonę przy zegarze i wybór z listy - bez szukania w Ustawieniach Windows.",
                        "A display manager that lives in the system tray: quick resolution and refresh rate switching, always at your monitor's full refresh rate. " +
                        "Just right-click the icon next to the clock and pick from the list - no digging through Windows Settings."),
                    links),
                ArticleCard(L.T("Zamysł", "The idea"),
                    L.T("• Szybko: wszystkie tryby, które obsługuje sterownik, są pod ręką w menu traya. Ulubione rozdzielczości skracają listę do tego, czego naprawdę używasz.\n" +
                        "• Zawsze pełne odświeżanie: monitor dostaje cały czas swój natywny sygnał (np. 5120 × 1440 @ 240 Hz), a zmienia się tylko rozdzielczość pulpitu. " +
                        "Obraz skaluje karta graficzna, więc gry i pulpit działają w wybranej rozdzielczości bez spadku do 60 Hz.\n" +
                        "• Własne rozdzielczości: na kartach NVIDIA możesz dodać rozdzielczość, której nie ma na liście sterownika (np. 3440 × 1440 na ekranie 32:9).\n" +
                        "• Bezpiecznie: każda zmiana czeka na potwierdzenie, a bez odpowiedzi poprzedni tryb wraca sam.",
                        "• Fast: every mode your driver supports is right there in the tray menu. Favorite resolutions shorten the list to what you actually use.\n" +
                        "• Always full refresh rate: the monitor keeps receiving its native signal (e.g. 5120 × 1440 @ 240 Hz) and only the desktop resolution changes. " +
                        "The graphics card scales the image, so games and the desktop run at the chosen resolution without dropping to 60 Hz.\n" +
                        "• Custom resolutions: on NVIDIA cards you can add a resolution the driver doesn't list (e.g. 3440 × 1440 on a 32:9 screen).\n" +
                        "• Safe: every change waits for confirmation, and without an answer the previous mode comes back on its own."),
                    null),
                ArticleCard(L.T("Jak to działa", "How it works"),
                    L.T("Lista trybów pochodzi z WinAPI (EnumDisplaySettings) - to te same tryby co w Ustawieniach Windows. " +
                        "Przy natywnym sygnale aplikacja używa API DisplayConfig (SetDisplayConfig): zmienia tylko tryb źródła (pulpit), " +
                        "a tryb celu (sygnał do monitora) zostawia w natywnym taktowaniu ze skalowaniem na GPU. " +
                        "Własne rozdzielczości są dopisywane do listy trybów sterownika NVIDIA (wartość NV_Modes w rejestrze); " +
                        "przed pierwszą zmianą aplikacja robi jej kopię zapasową i usuwa tylko wpisy, które sama dodała.",
                        "The mode list comes from WinAPI (EnumDisplaySettings) - the same modes as in Windows Settings. " +
                        "With the native signal, the app uses the DisplayConfig API (SetDisplayConfig): it changes only the source mode (the desktop) " +
                        "and keeps the target mode (the signal to the monitor) at the native timing with GPU scaling. " +
                        "Custom resolutions are added to the NVIDIA driver's mode list (the NV_Modes registry value); " +
                        "before the first change the app backs it up, and it only removes entries it added itself."),
                    null),
                ArticleCard(L.T("Ten komputer", "This computer"),
                    L.T("Karta graficzna: ", "Graphics card: ") + gpu + "\n" +
                    L.T("Monitory: ", "Displays: ") + monitors + "\n" +
                    L.T("Własne rozdzielczości: ", "Custom resolutions: ") +
                    (NvModes.IsAvailable() ? L.T("dostępne (NVIDIA)", "available (NVIDIA)") : L.T("niedostępne (wymagana karta NVIDIA)", "not available (NVIDIA card required)")),
                    null));
        }

        private Control BuildHelpPage()
        {
            return ScrollStack(
                ArticleCard(L.T("Zmiana rozdzielczości", "Changing the resolution"),
                    L.T("• Prawy klik na ikonę w trayu i wybierz rozdzielczość. Odświeżanie zmienisz w podmenu „Odświeżanie”.\n" +
                        "• Dwuklik na ikonę otwiera to okno. W sekcji Monitory wybierz rozdzielczość, częstotliwość i kliknij „Zastosuj” (albo kliknij dwukrotnie wiersz).\n" +
                        "• Przy kilku monitorach każdy ma własne podmenu w trayu i własną kartę w sekcji Monitory.",
                        "• Right-click the tray icon and pick a resolution. Change the refresh rate in the Refresh rate submenu.\n" +
                        "• Double-click the icon to open this window. In Displays, pick a resolution and refresh rate, then click Apply (or double-click the row).\n" +
                        "• With several monitors, each one has its own submenu in the tray and its own card in Displays."),
                    null),
                ArticleCard(L.T("Ulubione", "Favorites"),
                    L.T("Kliknij serduszko przy rozdzielczości na liście. Gdy masz co najmniej jedną ulubioną, menu w trayu pokazuje tylko ulubione i natywną rozdzielczość monitora. " +
                        "Pozostałe są w podmenu „Wszystkie rozdzielczości”. To zachowanie możesz wyłączyć w Opcjach.",
                        "Click the heart next to a resolution in the list. When you have at least one favorite, the tray menu shows only your favorites and the monitor's native resolution. " +
                        "The rest are in the All resolutions submenu. You can turn this off in Options."),
                    null),
                ArticleCard(L.T("Skróty klawiszowe", "Hotkeys"),
                    L.T("W sekcji „Skróty klawiszowe” kliknij pole skrótu, naciśnij kombinację (np. Ctrl + Alt + 1), wybierz rozdzielczość i odświeżanie, kliknij „Dodaj skrót”. " +
                        "Skróty działają w całym systemie, także w grach. Przycisk „Ctrl + Alt + 1…9 dla ulubionych” przypisze skróty do wszystkich ulubionych naraz. " +
                        "Jeśli przy skrócie widać „Zajęty przez inny program”, wybierz inną kombinację.",
                        "In Hotkeys, click the hotkey field, press a combination (e.g. Ctrl + Alt + 1), pick a resolution and refresh rate, then click Add hotkey. " +
                        "Hotkeys work system-wide, including in games. The Ctrl + Alt + 1…9 for favorites button assigns hotkeys to all favorites at once. " +
                        "If a hotkey shows Taken by another app, pick a different combination."),
                    null),
                ArticleCard(L.T("Nakładka z ulubionymi", "Favorites overlay"),
                    L.T("Naciśnij skrót nakładki (domyślnie Win + `) albo wybierz ją z menu w trayu. Na środku ekranu pojawią się kafelki z ulubionymi " +
                        "rozdzielczościami i natywną rozdzielczością monitora. Wybierz kafelek myszą, strzałkami albo Tab i zatwierdź Enterem - albo naciśnij jego numer (1-9). " +
                        "Esc albo kliknięcie obok zamyka nakładkę. Skrót zmienisz w sekcji „Skróty klawiszowe”.",
                        "Press the overlay hotkey (Win + ` by default) or pick it from the tray menu. Tiles with your favorite resolutions and the monitor's native " +
                        "resolution appear in the middle of the screen. Pick a tile with the mouse, the arrows or Tab and confirm with Enter - or press its number (1-9). " +
                        "Esc or a click outside closes the overlay. Change the hotkey in the Hotkeys section."),
                    null),
                ArticleCard(L.T("Kopia konfiguracji", "Configuration backup"),
                    L.T("W Opcjach, w sekcji „Konfiguracja”, możesz wyeksportować wszystkie ustawienia, ulubione, skróty i własne rozdzielczości do pliku JSON " +
                        "i wczytać je później, np. po reinstalacji Windows albo na innym komputerze. Po imporcie własne rozdzielczości zapisz w sterowniku.",
                        "In Options, under Configuration, you can export all settings, favorites, hotkeys and custom resolutions to a JSON file " +
                        "and load them later, e.g. after reinstalling Windows or on another computer. After importing, save custom resolutions to the driver."),
                    null),
                ArticleCard(L.T("Pełne odświeżanie (np. 240 Hz)", "Full refresh rate (e.g. 240 Hz)"),
                    L.T("Włącz w Opcjach „Zawsze natywny sygnał” (domyślnie włączone). Monitor zostaje w natywnym trybie, a obraz skaluje karta graficzna. " +
                        "W sekcji Monitory pole „Sygnał do monitora” pokazuje, co monitor faktycznie dostaje. Sposób skalowania (proporcje, rozciągnięcie, środek) też ustawisz w Opcjach.",
                        "Turn on Always native signal in Options (on by default). The monitor stays in its native mode and the graphics card scales the image. " +
                        "In Displays, the Signal to monitor field shows what the monitor actually receives. You can also set the scaling style (aspect, stretch, center) in Options."),
                    null),
                ArticleCard(L.T("Własne rozdzielczości (NVIDIA)", "Custom resolutions (NVIDIA)"),
                    L.T("Tylko karty graficzne NVIDIA.\n" +
                        "1. W sekcji „Własne rozdzielczości” wpisz szerokość i wysokość, kliknij „Dodaj”.\n" +
                        "2. Kliknij „Zapisz w sterowniku” i zgódź się na uprawnienia administratora.\n" +
                        "3. Wybierz „Zapisz i uruchom ponownie sterownik” - ekran zgaśnie na kilka sekund.\n" +
                        "Rozdzielczość nie może być większa od natywnej. Po aktualizacji sterownika lista może się wyczyścić - wtedy zapisz ją ponownie.",
                        "NVIDIA graphics cards only.\n" +
                        "1. In Custom resolutions, enter a width and height and click Add.\n" +
                        "2. Click Save to driver and allow administrator rights.\n" +
                        "3. Choose Save and restart driver - the screen goes black for a few seconds.\n" +
                        "A resolution can't be larger than the native one. A driver update may clear the list - just save it again."),
                    null),
                ArticleCard(L.T("Coś poszło nie tak", "Something went wrong"),
                    L.T("• Czarny ekran albo zły obraz po zmianie: nic nie klikaj - po kilkunastu sekundach poprzedni tryb wróci sam. Klawisz Esc też przywraca.\n" +
                        "• Rozdzielczość działa tylko w 60 Hz: włącz „Zawsze natywny sygnał”.\n" +
                        "• Własnej rozdzielczości nie ma na liście: uruchom ponownie sterownik w sekcji „Własne rozdzielczości” albo komputer.\n" +
                        "• Ikony nie ma w trayu: sprawdź ukryte ikony (strzałka przy zegarze) albo uruchom ResolutionTray.exe ponownie.",
                        "• Black screen or a bad picture after a change: don't click anything - the previous mode comes back on its own after a few seconds. Esc also reverts.\n" +
                        "• A resolution only runs at 60 Hz: turn on Always native signal.\n" +
                        "• A custom resolution is missing from the list: restart the driver in Custom resolutions, or restart the computer.\n" +
                        "• The icon is not in the tray: check hidden icons (the arrow next to the clock) or run ResolutionTray.exe again."),
                    null));
        }

        // ================================================================== Ekran: własne rozdzielczości

        private Control BuildCustomPage()
        {
            Palette p = Theme.Current;
            Panel panel = new BufferedPanel();
            panel.BackColor = p.Surface;

            bool nv = NvModes.IsAvailable();
            int maxW = _displays.Count > 0 ? _displays.Max(x => x.Native.Width) : 0;
            int maxH = _displays.Count > 0 ? _displays.Max(x => x.Native.Height) : 0;
            DisplayInfo d = Selected;
            string native = d != null ? d.Native.FullText : "";

            // --- opis
            RoundedPanel infoCard = new RoundedPanel(nv ? p.AccentSoft : p.Card);
            infoCard.BorderColor = nv ? Theme.Blend(p.AccentSoft, p.Accent, 0.35f) : p.Border;
            infoCard.Padding = new Padding(S(18), S(14), S(18), S(14));
            string text = nv
                ? L.T("Sterownik NVIDIA przyjmuje tylko rozdzielczości ze swojej listy trybów. Tutaj dopisujesz do niej własne. " +
                      "Kliknij „Zapisz w sterowniku”: Windows zapyta o uprawnienia administratora, a nowe rozdzielczości pojawią się " +
                      "po ponownym uruchomieniu sterownika (ekran zgaśnie na kilka sekund) albo komputera.\n\n" +
                      "Przy włączonej opcji „Zawsze natywny sygnał” monitor dostaje cały czas " + native + ", a karta skaluje obraz " +
                      "do wybranej rozdzielczości pulpitu. Dzięki temu każda rozdzielczość, także własna, działa z pełnym odświeżaniem.",
                      "The NVIDIA driver only accepts resolutions from its own mode list. Here you add your own to it. " +
                      "Click Save to driver: Windows asks for administrator rights, and the new resolutions appear " +
                      "after the driver restarts (the screen goes black for a few seconds) or after a computer restart.\n\n" +
                      "With Always native signal on, the monitor keeps receiving " + native + " and the graphics card scales the image " +
                      "to the chosen desktop resolution. That way every resolution, including custom ones, runs at the full refresh rate.")
                : L.T("Własne rozdzielczości są na razie dostępne tylko na kartach NVIDIA. Na tym komputerze nie znaleziono sterownika NVIDIA " +
                      "z listą trybów (NV_Modes).",
                      "Custom resolutions are currently available only on NVIDIA cards. No NVIDIA driver with a mode list (NV_Modes) " +
                      "was found on this computer.");
            TextBlock tb = new TextBlock(text, Theme.UiFont(9.5f), p.Text);
            tb.Dock = DockStyle.Top;
            tb.SizeChanged += delegate { infoCard.Height = tb.Height + infoCard.Padding.Vertical; };
            infoCard.Controls.Add(tb);
            infoCard.Height = S(120);

            // --- dodawanie
            Panel addRow = new BufferedPanel();
            addRow.Height = S(70);
            addRow.BackColor = p.Surface;
            addRow.Padding = new Padding(0, S(22), 0, 0);
            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.BackColor = p.Surface;
            flow.WrapContents = false;

            Control wHost, hHost;
            _wBox = MakeNumberBox(out wHost);
            _hBox = MakeNumberBox(out hHost);
            FlatButton add = new FlatButton(L.T("Dodaj", "Add"), true);
            add.Margin = new Padding(S(6), S(1), S(14), 0);
            add.Click += delegate { AddCustom(); };
            flow.Controls.Add(FlowLabel(L.T("Szerokość", "Width"), p.TextMuted));
            flow.Controls.Add(wHost);
            flow.Controls.Add(FlowLabel("\u00D7", p.TextMuted));
            flow.Controls.Add(FlowLabel(L.T("Wysokość", "Height"), p.TextMuted));
            flow.Controls.Add(hHost);
            flow.Controls.Add(add);
            if (maxW > 0) flow.Controls.Add(FlowLabel(L.T("maks. ", "max ") + DisplayMode.Format(maxW, maxH), p.TextMuted));
            addRow.Controls.Add(flow);

            Label msg = MakeLabel(_customMessage ?? "", Theme.SemiBold(9.25f), _customMessage != null ? _customMessageColor : p.TextMuted);
            msg.Height = S(30);
            msg.TextAlign = ContentAlignment.MiddleLeft;

            SectionHeader listHdr = new SectionHeader(L.T("TWOJE ROZDZIELCZOŚCI", "YOUR RESOLUTIONS"),
                L.T("Kopia zapasowa listy trybów: %LOCALAPPDATA%\\ResolutionTray", "Mode list backup: %LOCALAPPDATA%\\ResolutionTray"));
            listHdr.Height = S(40);

            // --- lista
            RoundedPanel listHost = new RoundedPanel(p.Card);
            listHost.BorderColor = p.Border;
            listHost.Padding = new Padding(S(4));
            List<CustomRow> rows = BuildCustomRows(nv);
            if (rows.Count == 0)
            {
                Label empty = MakeLabel(L.T("Nie dodano jeszcze żadnej rozdzielczości.\nWpisz szerokość i wysokość powyżej, np. 3440 × 1440.",
                                            "No resolutions added yet.\nEnter a width and height above, e.g. 3440 × 1440."),
                    Theme.UiFont(9.75f), p.TextMuted);
                empty.TextAlign = ContentAlignment.MiddleCenter;
                empty.Dock = DockStyle.Fill;
                listHost.Controls.Add(empty);
            }
            else
            {
                CustomList list = new CustomList();
                list.Dock = DockStyle.Fill;
                list.RowAction += OnCustomRowAction;
                foreach (CustomRow r in rows) list.Items.Add(r);
                listHost.Controls.Add(list);
            }

            // --- stopka
            Panel footer = new BufferedPanel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = S(58);
            footer.BackColor = p.Surface;
            footer.Padding = new Padding(0, S(18), 0, 0);
            Label note = MakeLabel(_working ? L.T("Czekam na zakończenie operacji…", "Waiting for the operation to finish…") : "",
                Theme.UiFont(9f), p.TextMuted);
            note.TextAlign = ContentAlignment.MiddleLeft;
            note.Dock = DockStyle.Fill;
            FlatButton save = new FlatButton(L.T("Zapisz w sterowniku", "Save to driver"), true);
            save.Dock = DockStyle.Right;
            save.Click += delegate { SaveToDriver(); };
            Panel spacer = new BufferedPanel();
            spacer.Width = S(8);
            spacer.Dock = DockStyle.Right;
            spacer.BackColor = p.Surface;
            FlatButton restart = new FlatButton(L.T("Uruchom ponownie sterownik", "Restart driver"), false);
            restart.Dock = DockStyle.Right;
            restart.Click += delegate { RestartDriver(); };
            footer.Controls.Add(note);
            footer.Controls.Add(restart);
            footer.Controls.Add(spacer);
            footer.Controls.Add(save);

            if (!nv || _working)
            {
                save.Enabled = false;
                restart.Enabled = false;
                add.Enabled = nv && !_working;
            }
            if (!nv) { _wBox.Enabled = false; _hBox.Enabled = false; }

            Stack(panel, listHost, infoCard, addRow, msg, listHdr);
            panel.Controls.Add(footer);
            return panel;
        }

        private Label FlowLabel(string text, Color color)
        {
            Label l = MakeLabel(text, Theme.UiFont(9.75f), color);
            l.AutoEllipsis = false;
            l.Height = S(38);
            l.Width = TextRenderer.MeasureText(text, l.Font).Width + S(2);
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Margin = new Padding(0, 0, S(8), 0);
            return l;
        }

        private TextBox MakeNumberBox(out Control host)
        {
            Palette p = Theme.Current;
            RoundedPanel h = new RoundedPanel(p.Card);
            h.BorderColor = p.Border;
            h.Radius = S(8);
            h.Size = new Size(S(96), S(38));
            h.Margin = new Padding(0, 0, S(10), 0);
            h.Cursor = Cursors.IBeam;

            TextBox tb = new TextBox();
            tb.BorderStyle = BorderStyle.None;
            tb.BackColor = p.Card;
            tb.ForeColor = p.Text;
            tb.Font = Theme.UiFont(10.5f);
            tb.MaxLength = 5;
            tb.TextAlign = HorizontalAlignment.Center;
            tb.Width = h.Width - S(20);
            tb.Location = new Point(S(10), (h.Height - tb.PreferredHeight) / 2 + S(1));
            tb.KeyPress += (s, e) =>
            {
                if (e.KeyChar == '\r') { e.Handled = true; AddCustom(); return; }
                if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true;
            };
            h.Controls.Add(tb);
            h.Click += delegate { tb.Focus(); };
            host = h;
            return tb;
        }

        // Rozdzielczość -> najwyższe odświeżanie, w jakim jest dostępna na dowolnym ekranie.
        private Dictionary<string, int> ActiveModes()
        {
            Dictionary<string, int> map = new Dictionary<string, int>();
            bool gpu = AppSettings.GpuScaling;
            foreach (DisplayInfo d in _displays)
                foreach (ResolutionOption o in DisplayManager.Options(d, gpu))
                {
                    int hz, max = o.Rates.Count > 0 ? o.Rates.Max() : 0;
                    if (!map.TryGetValue(o.Key, out hz) || max > hz) map[o.Key] = max;
                }
            return map;
        }

        private List<CustomRow> BuildCustomRows(bool nv)
        {
            Palette p = Theme.Current;
            List<string> desired = AppSettings.CustomResolutions;
            List<string> added = AppSettings.NvAddedModes;
            HashSet<string> present = nv ? NvModes.ReadPresent() : new HashSet<string>();
            Dictionary<string, int> active = ActiveModes();

            List<CustomRow> rows = new List<CustomRow>();
            foreach (string key in desired)
            {
                CustomRow r = NewRow(key);
                int hz;
                if (active.TryGetValue(key, out hz))
                {
                    r.Status = L.T("Aktywna", "Active") + "  \u00B7  " + L.T("do ", "up to ") + hz + " Hz";
                    r.StatusColor = p.Success;
                }
                else if (present.Contains(key))
                {
                    r.Status = L.T("Zapisana w sterowniku  \u00B7  uruchom ponownie sterownik", "Saved to driver  \u00B7  restart the driver");
                    r.StatusColor = p.Warning;
                }
                else
                {
                    r.Status = L.T("Niezapisana  \u00B7  kliknij „Zapisz w sterowniku”", "Not saved  \u00B7  click Save to driver");
                    r.StatusColor = p.TextMuted;
                }
                r.IsRemove = true;
                rows.Add(r);
            }
            foreach (string key in added.Where(a => !desired.Contains(a)))
            {
                if (!present.Contains(key)) continue; // już usunięta ze sterownika
                CustomRow r = NewRow(key);
                r.Status = L.T("Zostanie usunięta ze sterownika po zapisaniu", "Will be removed from the driver when you save");
                r.StatusColor = p.Danger;
                r.IsRemove = false;
                rows.Add(r);
            }
            return rows.OrderByDescending(r => r.Width).ThenByDescending(r => r.Height).ToList();
        }

        private static CustomRow NewRow(string key)
        {
            CustomRow r = new CustomRow();
            r.Key = key;
            AppSettings.TryParseRes(key, out r.Width, out r.Height);
            return r;
        }

        private void SetCustomMessage(string text, Color color)
        {
            _customMessage = text;
            _customMessageColor = color;
        }

        private void AddCustom()
        {
            if (_wBox == null || _hBox == null) return;
            Palette p = Theme.Current;
            int w, h;
            if (!int.TryParse(_wBox.Text, out w) || !int.TryParse(_hBox.Text, out h))
            {
                SetCustomMessage(L.T("Podaj szerokość i wysokość w pikselach.", "Enter a width and height in pixels."), p.Danger);
                Later(BuildUi);
                return;
            }
            int maxW = _displays.Count > 0 ? _displays.Max(x => x.Native.Width) : 0;
            int maxH = _displays.Count > 0 ? _displays.Max(x => x.Native.Height) : 0;
            string key = w + "x" + h;
            string label = DisplayMode.Format(w, h);
            List<string> desired = AppSettings.CustomResolutions;

            if (w < 640 || h < 480)
                SetCustomMessage(L.T("Minimalna rozdzielczość to 640 × 480.", "The minimum resolution is 640 × 480."), p.Danger);
            else if (w > maxW || h > maxH)
                SetCustomMessage(L.T("Rozdzielczość nie może być większa niż natywna (", "The resolution can't be larger than the native one (") +
                                 DisplayMode.Format(maxW, maxH) + L.T("). Karta może obraz tylko pomniejszać.", "). The card can only scale the image down."), p.Danger);
            else if (desired.Contains(key))
                SetCustomMessage(label + L.T(" jest już na liście.", " is already on the list."), p.Warning);
            else if (ActiveModes().ContainsKey(key) && !AppSettings.NvAddedModes.Contains(key))
                SetCustomMessage(label + L.T(" jest już dostępna w systemie (sekcja Monitory).", " is already available (see Displays)."), p.Warning);
            else
            {
                desired.Add(key);
                AppSettings.CustomResolutions = desired;
                SetCustomMessage(L.T("Dodano ", "Added ") + label + L.T(". Kliknij „Zapisz w sterowniku”, aby ją włączyć.", ". Click Save to driver to enable it."), p.Success);
            }
            Later(BuildUi);
        }

        private void OnCustomRowAction(object sender, RowActionEventArgs e)
        {
            Palette p = Theme.Current;
            List<string> desired = AppSettings.CustomResolutions;
            string label = DisplayMode.Format(e.Row.Width, e.Row.Height);
            if (e.Row.IsRemove)
            {
                desired.Remove(e.Row.Key);
                bool inDriver = AppSettings.NvAddedModes.Contains(e.Row.Key);
                SetCustomMessage(inDriver
                    ? L.T("Usunięto ", "Removed ") + label + L.T(" z listy. Kliknij „Zapisz w sterowniku”, aby usunąć ją też ze sterownika.",
                                                                 " from the list. Click Save to driver to remove it from the driver too.")
                    : L.T("Usunięto ", "Removed ") + label + ".", p.TextMuted);
            }
            else
            {
                if (!desired.Contains(e.Row.Key)) desired.Add(e.Row.Key);
                SetCustomMessage(L.T("Przywrócono ", "Restored ") + label + ".", p.TextMuted);
            }
            AppSettings.CustomResolutions = desired;
            Later(BuildUi);
        }

        private void SaveToDriver()
        {
            if (_working) return;
            Palette p = Theme.Current;
            List<string> desired = AppSettings.CustomResolutions;
            List<string> added = AppSettings.NvAddedModes;
            HashSet<string> present = NvModes.ReadPresent();
            List<string> toAdd = desired.Where(x => !present.Contains(x)).ToList();
            List<string> toRemove = added.Where(a => !desired.Contains(a) && present.Contains(a)).ToList();

            if (toAdd.Count == 0 && toRemove.Count == 0)
            {
                SetCustomMessage(L.T("Sterownik ma już aktualną listę. Jeśli rozdzielczości nie widać, uruchom ponownie sterownik.",
                                     "The driver already has the current list. If a resolution is missing, restart the driver."), p.TextMuted);
                Later(BuildUi);
                return;
            }

            List<string> parts = new List<string>();
            if (toAdd.Count > 0) parts.Add(L.T("Dodane zostaną: ", "Will be added: ") + string.Join(", ", toAdd.Select(Pretty)) + ".");
            if (toRemove.Count > 0) parts.Add(L.T("Usunięte zostaną: ", "Will be removed: ") + string.Join(", ", toRemove.Select(Pretty)) + ".");
            parts.Add("");
            parts.Add(L.T("Windows poprosi o uprawnienia administratora. Nowe tryby zadziałają po ponownym uruchomieniu sterownika: " +
                          "ekran zgaśnie wtedy na kilka sekund, a otwarte gry mogą się zamknąć.",
                          "Windows will ask for administrator rights. The new modes work after the driver restarts: " +
                          "the screen goes black for a few seconds and open games may close."));

            DialogResult answer = ThemedDialog.Ask(this, L.T("Zapisać zmiany w sterowniku NVIDIA?", "Save changes to the NVIDIA driver?"), string.Join("\n", parts),
                new DialogButton(L.T("Zapisz i uruchom ponownie sterownik", "Save and restart driver"), DialogResult.Yes, true),
                new DialogButton(L.T("Tylko zapisz", "Save only"), DialogResult.No, false),
                new DialogButton(L.T("Anuluj", "Cancel"), DialogResult.Cancel, false));
            if (answer != DialogResult.Yes && answer != DialogResult.No) return;
            bool restart = answer == DialogResult.Yes;

            try { NvModes.BackupOnce(BackupPath); }
            catch (Exception ex)
            {
                SetCustomMessage(L.T("Nie udało się zapisać kopii zapasowej (", "Could not save the backup (") + ex.Message +
                                 L.T("). Nic nie zmieniono.", "). Nothing was changed."), p.Danger);
                Later(BuildUi);
                return;
            }

            List<string> newAdded = added.Where(a => desired.Contains(a)).Union(toAdd).Distinct().ToList();
            string args = "--nv-apply " + Arg(desired) + " " + Arg(toRemove) + (restart ? " --restart-driver" : "");

            RunElevated(args, code =>
            {
                if (code == NvModes.ExitOk || code == NvModes.ExitRestartFailed)
                    AppSettings.NvAddedModes = newAdded;

                if (code == NvModes.ExitOk)
                    SetCustomMessage(restart
                        ? L.T("Zapisano i ponownie uruchomiono sterownik. Nowe rozdzielczości są w sekcji Monitory i w menu w trayu.",
                              "Saved and restarted the driver. The new resolutions are in Displays and in the tray menu.")
                        : L.T("Zapisano w sterowniku. Rozdzielczości pojawią się po ponownym uruchomieniu sterownika albo komputera.",
                              "Saved to the driver. The resolutions appear after the driver or computer restarts."), p.Success);
                else if (code == -1223)
                    SetCustomMessage(L.T("Anulowano: nie udzielono uprawnień administratora.", "Cancelled: administrator rights were not granted."), p.TextMuted);
                else
                    SetCustomMessage(NvModes.ExitText(code), code == NvModes.ExitRestartFailed ? p.Warning : p.Danger);
            });
        }

        private void RestartDriver()
        {
            if (_working) return;
            Palette p = Theme.Current;
            DialogResult answer = ThemedDialog.Ask(this, L.T("Uruchomić ponownie sterownik karty?", "Restart the graphics driver?"),
                L.T("Ekran zgaśnie na kilka sekund, a otwarte gry i programy 3D mogą się zamknąć. Windows poprosi o uprawnienia administratora.",
                    "The screen goes black for a few seconds and open games and 3D apps may close. Windows will ask for administrator rights."),
                new DialogButton(L.T("Uruchom ponownie", "Restart"), DialogResult.Yes, true),
                new DialogButton(L.T("Anuluj", "Cancel"), DialogResult.Cancel, false));
            if (answer != DialogResult.Yes) return;

            RunElevated("--nv-restart", code =>
            {
                if (code == NvModes.ExitOk) SetCustomMessage(L.T("Sterownik został ponownie uruchomiony.", "The driver was restarted."), p.Success);
                else if (code == -1223) SetCustomMessage(L.T("Anulowano: nie udzielono uprawnień administratora.", "Cancelled: administrator rights were not granted."), p.TextMuted);
                else SetCustomMessage(L.T("Nie udało się ponownie uruchomić sterownika. Uruchom ponownie komputer.",
                                          "Could not restart the driver. Restart your computer."), p.Danger);
            });
        }

        private static string Pretty(string key)
        {
            int w, h;
            return AppSettings.TryParseRes(key, out w, out h) ? DisplayMode.Format(w, h) : key;
        }

        private static string Arg(List<string> list)
        {
            return list.Count == 0 ? "-" : string.Join(";", list);
        }

        // Uruchamia tę samą aplikację z uprawnieniami administratora i czeka na wynik w tle.
        private void RunElevated(string args, Action<int> done)
        {
            _working = true;
            SetCustomMessage(L.T("Czekam na zgodę administratora…", "Waiting for administrator approval…"), Theme.Current.TextMuted);
            Later(BuildUi);

            ThreadPool.QueueUserWorkItem(delegate
            {
                int code;
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath, args);
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    using (Process pr = Process.Start(psi))
                    {
                        pr.WaitForExit();
                        code = pr.ExitCode;
                    }
                }
                catch (Win32Exception ex) { code = ex.NativeErrorCode == 1223 ? -1223 : -1; }
                catch { code = -1; }

                Later(delegate
                {
                    _working = false;
                    done(code);
                    RefreshAll();
                    // Po restarcie sterownika lista trybów odświeża się z opóźnieniem.
                    System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
                    t.Interval = 3000;
                    t.Tick += delegate { t.Stop(); t.Dispose(); if (!IsDisposed) RefreshAll(); };
                    t.Start();
                });
            });
        }
    }
}
