using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ResolutionTray
{
    // Okno główne: monitory, tryby ekranu, własne rozdzielczości i ustawienia.
    internal sealed class MainForm : Form
    {
        private static int S(int px) { return Theme.S(px); }

        private List<DisplayInfo> _displays = new List<DisplayInfo>();
        private string _device;          // wybrany ekran
        private int _tab;                // 0 = tryby, 1 = własne rozdzielczości
        private string _rowKey;          // wybrana rozdzielczość na liście
        private int _hz;                 // wybrane odświeżanie
        private bool _changing;          // trwa zmiana trybu
        private bool _working;           // trwa operacja z uprawnieniami administratora
        private string _customMessage;
        private Color _customMessageColor;

        // zakładka "Tryby"
        private ModeList _modeList;
        private FlowLayoutPanel _hzFlow;
        private Label _status;
        private FlatButton _apply;

        // zakładka "Własne rozdzielczości"
        private TextBox _wBox, _hBox;

        private readonly Icon _bigIcon = TrayApp.LoadAppIcon(new Size(64, 64));

        private static string BackupPath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ResolutionTray", "NV_Modes_backup.txt");
            }
        }

        public MainForm()
        {
            Text = "ResolutionTray";
            Icon = TrayApp.LoadAppIcon(new Size(32, 32));
            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.UiFont(9.75f);
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(S(1120), S(920));
            MinimumSize = new Size(S(980), S(720));
            DoubleBuffered = true;

            LoadData();
            BuildUi();

            Theme.Changed += OnThemeChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(this);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Theme.Changed -= OnThemeChanged;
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

        private static string Plural(int n, string one, string few, string many)
        {
            if (n == 1) return one;
            int m10 = n % 10, m100 = n % 100;
            if (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) return few;
            return many;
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

        // ================================================================== Budowanie interfejsu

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

            Control right = BuildRight();
            Control left = BuildLeft();
            Control header = BuildHeader();
            Controls.Add(right);
            Controls.Add(left);
            Controls.Add(header);
            ResumeLayout(true);
        }

        private Control BuildHeader()
        {
            Palette p = Theme.Current;
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = S(84);
            header.BackColor = p.Background;
            int n = _displays.Count;
            string summary = n + " " + Plural(n, "monitor", "monitory", "monitorów") + "  \u00B7  " +
                             string.Join(", ", _displays.Select(d => d.AdapterName).Distinct());
            header.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                int x = S(24);
                g.DrawIcon(_bigIcon, new Rectangle(x, S(22), S(40), S(40)));
                TextRenderer.DrawText(g, "ResolutionTray", Theme.SemiBold(16f), new Point(x + S(52), S(18)), p.Text, p.Background);
                TextRenderer.DrawText(g, "Rozdzielczość i odświeżanie Twoich ekranów", Theme.UiFont(9.25f),
                    new Point(x + S(54), S(50)), p.TextMuted, p.Background);
                TextRenderer.DrawText(g, summary, Theme.UiFont(9f),
                    new Rectangle(0, S(22), header.Width - S(28), S(40)), p.TextMuted, p.Background,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
            };
            return header;
        }

        private Control BuildLeft()
        {
            Palette p = Theme.Current;
            Panel left = new Panel();
            left.Dock = DockStyle.Left;
            left.Width = S(348);
            left.BackColor = p.Background;
            left.Padding = new Padding(S(24), 0, S(8), S(20));

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.TopDown;
            flow.WrapContents = false;
            flow.AutoScroll = true;
            flow.BackColor = p.Background;
            flow.HandleCreated += delegate { Theme.ThemeScrollbars(flow); };

            SectionHeader monHdr = new SectionHeader("MONITORY", _displays.Count + " " + Plural(_displays.Count, "wykryty", "wykryte", "wykrytych"));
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

            SectionHeader setHdr = new SectionHeader("USTAWIENIA", null);
            setHdr.Width = S(288);
            setHdr.Margin = new Padding(0, S(14), 0, S(4));
            flow.Controls.Add(setHdr);
            flow.Controls.Add(BuildSettingsCard());

            left.Controls.Add(flow);
            return left;
        }

        private Control BuildSettingsCard()
        {
            Palette p = Theme.Current;
            int w = S(288), pad = S(16);
            RoundedPanel card = new RoundedPanel(p.Card);
            card.BorderColor = p.Border;
            card.Size = new Size(w, S(380));
            card.Margin = new Padding(0);

            Label themeLbl = MakeLabel("Motyw", Theme.SemiBold(9.75f), p.Text);
            themeLbl.SetBounds(pad, S(14), w - 2 * pad, S(22));
            card.Controls.Add(themeLbl);

            string[] names = { "Ciemny", "Jasny", "Systemowy" };
            ThemeMode[] modes = { ThemeMode.Dark, ThemeMode.Light, ThemeMode.System };
            int gap = S(6);
            int chipW = (w - 2 * pad - 2 * gap) / 3;
            for (int i = 0; i < 3; i++)
            {
                Chip chip = new Chip(names[i], modes[i]);
                chip.Font = Theme.SemiBold(9f);
                chip.SetBounds(pad + i * (chipW + gap), S(42), chipW, S(32));
                chip.Selected = Theme.Mode == modes[i];
                ThemeMode m = modes[i];
                chip.Click += delegate { Theme.SetMode(m); };
                card.Controls.Add(chip);
            }

            AddToggleRow(card, S(92), "Zawsze natywny sygnał", "Skalowanie na GPU, pełne odświeżanie",
                AppSettings.GpuScaling, v => { AppSettings.GpuScaling = v; _rowKey = null; Later(BuildUi); });

            Label scLbl = MakeLabel("Skalowanie obrazu", Theme.SemiBold(9.75f), p.Text);
            scLbl.SetBounds(pad, S(148), w - 2 * pad, S(22));
            card.Controls.Add(scLbl);
            string[] scNames = { "Proporcje", "Rozciągnij", "Środek" };
            uint[] scModes = { NativeMethods.DISPLAYCONFIG_SCALING_ASPECTRATIOCENTEREDMAX, NativeMethods.DISPLAYCONFIG_SCALING_STRETCHED,
                               NativeMethods.DISPLAYCONFIG_SCALING_CENTERED };
            for (int i = 0; i < 3; i++)
            {
                Chip chip = new Chip(scNames[i], scModes[i]);
                chip.Font = Theme.SemiBold(9f);
                chip.SetBounds(pad + i * (chipW + gap), S(176), chipW, S(32));
                chip.Selected = AppSettings.ScalingMode == scModes[i];
                chip.Enabled = AppSettings.GpuScaling;
                uint m = scModes[i];
                chip.Click += delegate
                {
                    if (AppSettings.ScalingMode == m) return;
                    Later(delegate
                    {
                        _changing = true;
                        try { ModeChanger.SetScaling(this, m); }
                        finally { _changing = false; }
                        RefreshAll();
                    });
                };
                card.Controls.Add(chip);
            }

            AddToggleRow(card, S(222), "Pytaj o potwierdzenie zmian", "Bez odpowiedzi tryb wraca po 15 s",
                AppSettings.AskConfirmation, v => AppSettings.AskConfirmation = v);
            AddToggleRow(card, S(278), "Uruchamiaj razem z Windows", "Ikona pojawi się w zasobniku",
                AppSettings.AutoStart, v =>
                {
                    try { AppSettings.AutoStart = v; }
                    catch (Exception ex) { ThemedDialog.Info(this, "Autostart", "Nie udało się zmienić autostartu: " + ex.Message); }
                });

            LinkText link = new LinkText("Ustawienia ekranu Windows  \u2197");
            link.Location = new Point(pad, S(340));
            link.Click += delegate { try { Process.Start("ms-settings:display"); } catch { } };
            card.Controls.Add(link);
            return card;
        }

        private void AddToggleRow(Control card, int y, string title, string sub, bool value, Action<bool> onChange)
        {
            Palette p = Theme.Current;
            int pad = S(16);
            ToggleSwitch t = new ToggleSwitch();
            t.Checked = value;
            t.Location = new Point(card.Width - pad - t.Width, y + S(10));
            t.CheckedChanged += delegate { onChange(t.Checked); };

            int textW = card.Width - 2 * pad - t.Width - S(8);
            Label l1 = MakeLabel(title, Theme.SemiBold(9.75f), p.Text);
            l1.SetBounds(pad, y, textW, S(22));
            Label l2 = MakeLabel(sub, Theme.UiFont(8.5f), p.TextMuted);
            l2.SetBounds(pad, y + S(22), textW, S(20));

            card.Controls.Add(l1);
            card.Controls.Add(l2);
            card.Controls.Add(t);
        }

        private Control BuildRight()
        {
            Palette p = Theme.Current;
            Panel right = new Panel();
            right.Dock = DockStyle.Fill;
            right.BackColor = p.Background;
            right.Padding = new Padding(S(8), 0, S(24), S(20));

            RoundedPanel surface = new RoundedPanel(p.Surface);
            surface.BorderColor = p.Border;
            surface.Radius = S(14);
            surface.Padding = new Padding(S(20), S(16), S(20), S(18));

            Panel tabs = new Panel();
            tabs.Height = S(52);
            tabs.BackColor = p.Surface;
            Chip t1 = new Chip("Tryby ekranu", 0);
            Chip t2 = new Chip("Własne rozdzielczości", 1);
            t1.Selected = _tab == 0;
            t2.Selected = _tab == 1;
            t1.Location = new Point(0, 0);
            t2.Location = new Point(t1.Right + S(8), 0);
            t1.Click += delegate { if (_tab != 0) { _tab = 0; Later(BuildUi); } };
            t2.Click += delegate { if (_tab != 1) { _tab = 1; Later(BuildUi); } };
            tabs.Controls.Add(t1);
            tabs.Controls.Add(t2);

            Control content = _tab == 0 ? BuildModesTab() : BuildCustomTab();
            Stack(surface, content, tabs);

            surface.Dock = DockStyle.Fill;
            right.Controls.Add(surface);
            return right;
        }

        // ================================================================== Zakładka: tryby ekranu

        private Control BuildModesTab()
        {
            Palette p = Theme.Current;
            Panel panel = new Panel();
            panel.BackColor = p.Surface;

            DisplayInfo d = Selected;
            if (d == null)
            {
                Label none = MakeLabel("Nie wykryto żadnego monitora.", Theme.UiFont(10f), p.TextMuted);
                none.TextAlign = ContentAlignment.MiddleCenter;
                none.Dock = DockStyle.Fill;
                panel.Controls.Add(none);
                return panel;
            }

            InfoPanel info = new InfoPanel();
            info.Title = d.MonitorName;
            info.Subtitle = "Ekran " + d.Number + (d.IsPrimary ? " \u00B7 główny" : "") + " \u00B7 " + d.AdapterName + " \u00B7 " + d.DeviceName.Replace(@"\\.\", "");
            bool gpu = AppSettings.GpuScaling;
            List<ResolutionOption> options = DisplayManager.Options(d, gpu);
            int resCount = options.Count;
            string signal = d.SignalWidth > 0
                ? DisplayMode.Format(d.SignalWidth, d.SignalHeight) + " @ " +
                  (d.ExactRefresh > 0 ? d.ExactRefresh.ToString("0.00", CultureInfo.CurrentCulture) : d.Current.Frequency.ToString()) + " Hz"
                : "—";
            info.Items.Add(new KeyValuePair<string, string>("Rozdzielczość pulpitu",
                d.Current.ResolutionText + "  ·  " + DisplayMode.Aspect(d.Current.Width, d.Current.Height)));
            info.Items.Add(new KeyValuePair<string, string>("Sygnał do monitora", signal));
            info.Items.Add(new KeyValuePair<string, string>("Natywna rozdzielczość",
                d.Native.ResolutionText + "  ·  " + DisplayMode.Aspect(d.Native.Width, d.Native.Height)));
            info.Items.Add(new KeyValuePair<string, string>("Złącze", d.Connection));
            info.Items.Add(new KeyValuePair<string, string>("Skalowanie obrazu", d.ScalingText));
            info.Items.Add(new KeyValuePair<string, string>("Skalowanie Windows (DPI)", d.ScalePercent + "%"));
            info.Items.Add(new KeyValuePair<string, string>("Orientacja", d.OrientationText));
            info.Items.Add(new KeyValuePair<string, string>("Pozycja na pulpicie", d.Bounds.X + ", " + d.Bounds.Y));
            info.Items.Add(new KeyValuePair<string, string>("Dostępne rozdzielczości",
                resCount + " " + Plural(resCount, "rozdzielczość", "rozdzielczości", "rozdzielczości") +
                (gpu ? "  ·  wszystkie do " + d.MaxFrequency + " Hz" : "")));

            SectionHeader resHdr = new SectionHeader("ROZDZIELCZOŚĆ PULPITU",
                gpu ? "Monitor zawsze dostaje " + d.Native.ResolutionText + "  ·  dwuklik = zastosuj"
                    : "Kliknij dwukrotnie, aby od razu zastosować");
            resHdr.Height = S(48);

            RoundedPanel listHost = new RoundedPanel(p.Card);
            listHost.BorderColor = p.Border;
            listHost.Padding = new Padding(S(4));
            _modeList = new ModeList();
            _modeList.Dock = DockStyle.Fill;
            listHost.Controls.Add(_modeList);

            HashSet<string> custom = new HashSet<string>(AppSettings.CustomResolutions);
            foreach (ResolutionOption o in options)
            {
                ModeRow row = new ModeRow();
                row.Width = o.Width;
                row.Height = o.Height;
                row.Rates = o.Rates;
                row.IsCurrent = o.Width == d.Current.Width && o.Height == d.Current.Height;
                row.IsNative = o.Width == d.Native.Width && o.Height == d.Native.Height;
                row.IsCustom = custom.Contains(row.Key);
                _modeList.Items.Add(row);
            }

            // stopka: odświeżanie + przycisk
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = S(150);
            footer.BackColor = p.Surface;

            SectionHeader hzHdr = new SectionHeader("CZĘSTOTLIWOŚĆ ODŚWIEŻANIA", "Dla wybranej rozdzielczości");
            hzHdr.Height = S(48);
            _hzFlow = new FlowLayoutPanel();
            _hzFlow.Height = S(40);
            _hzFlow.BackColor = p.Surface;
            _hzFlow.WrapContents = false;

            Panel bar = new Panel();
            bar.Height = S(62);
            bar.BackColor = p.Surface;
            bar.Padding = new Padding(0, S(20), 0, 0);
            _status = MakeLabel("", Theme.SemiBold(10f), p.TextMuted);
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.Dock = DockStyle.Fill;
            _apply = new FlatButton("Zastosuj", true);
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
            _modeList.DoubleClick += delegate { ApplySelected(); };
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
                _status.Text = "✓  To jest bieżący tryb tego ekranu";
                _status.ForeColor = p.TextMuted;
                _apply.Enabled = false;
            }
            else
            {
                _status.Text = "Zostanie ustawione:  " + target.FullText +
                    (gpu && !target.SameResolution(d.Native) ? "   (sygnał " + d.Native.ResolutionText + " @ " + _hz + " Hz)" : "");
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

        // ================================================================== Zakładka: własne rozdzielczości

        private Control BuildCustomTab()
        {
            Palette p = Theme.Current;
            Panel panel = new Panel();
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
                ? "Sterownik NVIDIA przyjmuje tylko rozdzielczości ze swojej listy trybów. Tutaj dopisujesz do niej własne. " +
                  "Kliknij „Zapisz w sterowniku”: Windows zapyta o uprawnienia administratora, a nowe rozdzielczości pojawią się " +
                  "po ponownym uruchomieniu sterownika (ekran zgaśnie na kilka sekund) albo komputera.\n\n" +
                  "Przy włączonej opcji „Zawsze natywny sygnał” monitor dostaje cały czas " + native + ", a karta skaluje obraz " +
                  "do wybranej rozdzielczości pulpitu. Dzięki temu każda rozdzielczość, także własna, działa z pełnym odświeżaniem."
                : "Własne rozdzielczości są na razie dostępne tylko na kartach NVIDIA. Na tym komputerze nie znaleziono sterownika NVIDIA " +
                  "z listą trybów (NV_Modes).";
            TextBlock tb = new TextBlock(text, Theme.UiFont(9.5f), p.Text);
            tb.Dock = DockStyle.Top;
            tb.SizeChanged += delegate { infoCard.Height = tb.Height + infoCard.Padding.Vertical; };
            infoCard.Controls.Add(tb);
            infoCard.Height = S(120);

            // --- dodawanie
            Panel addRow = new Panel();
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
            FlatButton add = new FlatButton("Dodaj", true);
            add.Margin = new Padding(S(6), S(1), S(14), 0);
            add.Click += delegate { AddCustom(); };
            flow.Controls.Add(FlowLabel("Szerokość", p.TextMuted));
            flow.Controls.Add(wHost);
            flow.Controls.Add(FlowLabel("\u00D7", p.TextMuted));
            flow.Controls.Add(FlowLabel("Wysokość", p.TextMuted));
            flow.Controls.Add(hHost);
            flow.Controls.Add(add);
            if (maxW > 0) flow.Controls.Add(FlowLabel("maks. " + DisplayMode.Format(maxW, maxH), p.TextMuted));
            addRow.Controls.Add(flow);

            Label msg = MakeLabel(_customMessage ?? "", Theme.SemiBold(9.25f), _customMessage != null ? _customMessageColor : p.TextMuted);
            msg.Height = S(30);
            msg.TextAlign = ContentAlignment.MiddleLeft;

            SectionHeader listHdr = new SectionHeader("TWOJE ROZDZIELCZOŚCI", "Kopia zapasowa listy trybów: %LOCALAPPDATA%\\ResolutionTray");
            listHdr.Height = S(40);

            // --- lista
            RoundedPanel listHost = new RoundedPanel(p.Card);
            listHost.BorderColor = p.Border;
            listHost.Padding = new Padding(S(4));
            CustomList list = new CustomList();
            list.Dock = DockStyle.Fill;
            list.RowAction += OnCustomRowAction;
            List<CustomRow> rows = BuildCustomRows(nv);
            foreach (CustomRow r in rows) list.Items.Add(r);
            if (rows.Count == 0)
            {
                Label empty = MakeLabel("Nie dodano jeszcze żadnej rozdzielczości.\nWpisz szerokość i wysokość powyżej, np. 3840 × 1440.",
                    Theme.UiFont(9.75f), p.TextMuted);
                empty.TextAlign = ContentAlignment.MiddleCenter;
                empty.Dock = DockStyle.Fill;
                listHost.Controls.Add(empty);
            }
            else listHost.Controls.Add(list);

            // --- stopka
            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = S(58);
            footer.BackColor = p.Surface;
            footer.Padding = new Padding(0, S(18), 0, 0);
            Label note = MakeLabel(_working ? "Czekam na zakończenie operacji…" : "", Theme.UiFont(9f), p.TextMuted);
            note.TextAlign = ContentAlignment.MiddleLeft;
            note.Dock = DockStyle.Fill;
            FlatButton save = new FlatButton("Zapisz w sterowniku", true);
            save.Dock = DockStyle.Right;
            save.Click += delegate { SaveToDriver(); };
            Panel spacer = new Panel();
            spacer.Width = S(8);
            spacer.Dock = DockStyle.Right;
            spacer.BackColor = p.Surface;
            FlatButton restart = new FlatButton("Uruchom ponownie sterownik", false);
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
                    r.Status = "Aktywna  \u00B7  do " + hz + " Hz";
                    r.StatusColor = p.Success;
                }
                else if (present.Contains(key))
                {
                    r.Status = "Zapisana w sterowniku  \u00B7  uruchom ponownie sterownik";
                    r.StatusColor = p.Warning;
                }
                else
                {
                    r.Status = "Niezapisana  \u00B7  kliknij „Zapisz w sterowniku”";
                    r.StatusColor = p.TextMuted;
                }
                r.Action = "Usuń";
                rows.Add(r);
            }
            foreach (string key in added.Where(a => !desired.Contains(a)))
            {
                if (!present.Contains(key)) continue; // już usunięta ze sterownika
                CustomRow r = NewRow(key);
                r.Status = "Zostanie usunięta ze sterownika po zapisaniu";
                r.StatusColor = p.Danger;
                r.Action = "Przywróć";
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
                SetCustomMessage("Podaj szerokość i wysokość w pikselach.", p.Danger);
                Later(BuildUi);
                return;
            }
            int maxW = _displays.Count > 0 ? _displays.Max(x => x.Native.Width) : 0;
            int maxH = _displays.Count > 0 ? _displays.Max(x => x.Native.Height) : 0;
            string key = w + "x" + h;
            List<string> desired = AppSettings.CustomResolutions;

            if (w < 640 || h < 480)
                SetCustomMessage("Minimalna rozdzielczość to 640 × 480.", p.Danger);
            else if (w > maxW || h > maxH)
                SetCustomMessage("Rozdzielczość nie może być większa niż natywna (" + DisplayMode.Format(maxW, maxH) +
                                 "). Karta może obraz tylko pomniejszać.", p.Danger);
            else if (desired.Contains(key))
                SetCustomMessage(DisplayMode.Format(w, h) + " jest już na liście.", p.Warning);
            else if (ActiveModes().ContainsKey(key) && !AppSettings.NvAddedModes.Contains(key))
                SetCustomMessage(DisplayMode.Format(w, h) + " jest już dostępna w systemie (zakładka „Tryby ekranu”).", p.Warning);
            else
            {
                desired.Add(key);
                AppSettings.CustomResolutions = desired;
                SetCustomMessage("Dodano " + DisplayMode.Format(w, h) + ". Kliknij „Zapisz w sterowniku”, aby ją włączyć.", p.Success);
            }
            Later(BuildUi);
        }

        private void OnCustomRowAction(object sender, RowActionEventArgs e)
        {
            Palette p = Theme.Current;
            List<string> desired = AppSettings.CustomResolutions;
            string label = DisplayMode.Format(e.Row.Width, e.Row.Height);
            if (e.Row.Action == "Usuń")
            {
                desired.Remove(e.Row.Key);
                bool inDriver = AppSettings.NvAddedModes.Contains(e.Row.Key);
                SetCustomMessage(inDriver
                    ? "Usunięto " + label + " z listy. Kliknij „Zapisz w sterowniku”, aby usunąć ją też ze sterownika."
                    : "Usunięto " + label + ".", p.TextMuted);
            }
            else
            {
                if (!desired.Contains(e.Row.Key)) desired.Add(e.Row.Key);
                SetCustomMessage("Przywrócono " + label + ".", p.TextMuted);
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
                SetCustomMessage("Sterownik ma już aktualną listę. Jeśli rozdzielczości nie widać, uruchom ponownie sterownik.", p.TextMuted);
                Later(BuildUi);
                return;
            }

            List<string> parts = new List<string>();
            if (toAdd.Count > 0) parts.Add("Dodane zostaną: " + string.Join(", ", toAdd.Select(Pretty)) + ".");
            if (toRemove.Count > 0) parts.Add("Usunięte zostaną: " + string.Join(", ", toRemove.Select(Pretty)) + ".");
            parts.Add("");
            parts.Add("Windows poprosi o uprawnienia administratora. Nowe tryby zadziałają po ponownym uruchomieniu sterownika: " +
                      "ekran zgaśnie wtedy na kilka sekund, a otwarte gry mogą się zamknąć.");

            DialogResult answer = ThemedDialog.Ask(this, "Zapisać zmiany w sterowniku NVIDIA?", string.Join("\n", parts),
                new DialogButton("Zapisz i uruchom ponownie sterownik", DialogResult.Yes, true),
                new DialogButton("Tylko zapisz", DialogResult.No, false),
                new DialogButton("Anuluj", DialogResult.Cancel, false));
            if (answer != DialogResult.Yes && answer != DialogResult.No) return;
            bool restart = answer == DialogResult.Yes;

            try { NvModes.BackupOnce(BackupPath); }
            catch (Exception ex)
            {
                SetCustomMessage("Nie udało się zapisać kopii zapasowej (" + ex.Message + "). Nic nie zmieniono.", p.Danger);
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
                        ? "Zapisano i ponownie uruchomiono sterownik. Nowe rozdzielczości są w zakładce „Tryby ekranu” i w menu w trayu."
                        : "Zapisano w sterowniku. Rozdzielczości pojawią się po ponownym uruchomieniu sterownika albo komputera.", p.Success);
                else if (code == -1223)
                    SetCustomMessage("Anulowano: nie udzielono uprawnień administratora.", p.TextMuted);
                else
                    SetCustomMessage(NvModes.ExitText(code), code == NvModes.ExitRestartFailed ? p.Warning : p.Danger);
            });
        }

        private void RestartDriver()
        {
            if (_working) return;
            Palette p = Theme.Current;
            DialogResult answer = ThemedDialog.Ask(this, "Uruchomić ponownie sterownik karty?",
                "Ekran zgaśnie na kilka sekund, a otwarte gry i programy 3D mogą się zamknąć. Windows poprosi o uprawnienia administratora.",
                new DialogButton("Uruchom ponownie", DialogResult.Yes, true),
                new DialogButton("Anuluj", DialogResult.Cancel, false));
            if (answer != DialogResult.Yes) return;

            RunElevated("--nv-restart", code =>
            {
                if (code == NvModes.ExitOk) SetCustomMessage("Sterownik został ponownie uruchomiony.", p.Success);
                else if (code == -1223) SetCustomMessage("Anulowano: nie udzielono uprawnień administratora.", p.TextMuted);
                else SetCustomMessage("Nie udało się ponownie uruchomić sterownika. Uruchom ponownie komputer.", p.Danger);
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
            SetCustomMessage("Czekam na zgodę administratora…", Theme.Current.TextMuted);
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
