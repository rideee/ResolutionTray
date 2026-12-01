using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ResolutionTray
{
    // Ekrany: skróty klawiszowe, sprzęt i sekcja konfiguracji w opcjach.
    internal sealed partial class MainForm
    {
        private HotkeyBox _hkBox;
        private ThemedCombo _hkDisplay, _hkRes, _hkHz;
        private string _hotkeyMessage;
        private Color _hotkeyMessageColor;
        private string _hkDevice;        // ekran wybrany w formularzu skrótów

        // ================================================================== Ekran: skróty klawiszowe

        private Control BuildHotkeysPage()
        {
            Palette p = Theme.Current;
            HotkeyManager.Resume();
            Panel panel = new BufferedPanel();
            panel.BackColor = p.Surface;

            TextBlock intro = new TextBlock(
                L.T("Przypisz kombinację klawiszy do rozdzielczości. Skróty działają w całym systemie, także w grach i przy zamkniętym oknie - " +
                    "wystarczy, że aplikacja działa w trayu. Zmiana przez skrót też pyta o potwierdzenie, jeśli ta opcja jest włączona.",
                    "Assign a key combination to a resolution. Hotkeys work system-wide, including in games and with this window closed - " +
                    "the app just needs to run in the tray. A change made with a hotkey also asks for confirmation if that option is on."),
                Theme.UiFont(9.5f), p.TextMuted);

            // --- formularz dodawania
            Panel addRow = new BufferedPanel();
            addRow.Height = S(68);
            addRow.BackColor = p.Surface;
            addRow.Padding = new Padding(0, S(18), 0, 0);
            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.BackColor = p.Surface;
            flow.WrapContents = false;

            if (_hkDevice == null || !_displays.Any(d => d.DeviceName == _hkDevice)) _hkDevice = _device;

            _hkBox = new HotkeyBox();
            _hkBox.Margin = new Padding(0, 0, S(10), 0);
            flow.Controls.Add(_hkBox);
            flow.Controls.Add(FlowLabel("\u2192", p.TextMuted));

            _hkDisplay = null;
            if (_displays.Count > 1)
            {
                _hkDisplay = new ThemedCombo();
                _hkDisplay.Width = S(200);
                _hkDisplay.Margin = new Padding(0, S(2), S(8), 0);
                foreach (DisplayInfo d in _displays)
                {
                    _hkDisplay.Items.Add(new ComboItem(d.Number + ". " + d.MonitorName, d.DeviceName));
                    if (d.DeviceName == _hkDevice) _hkDisplay.SelectedIndex = _hkDisplay.Items.Count - 1;
                }
                _hkDisplay.SelectedIndexChanged += delegate
                {
                    ComboItem it = _hkDisplay.SelectedItem as ComboItem;
                    if (it != null) { _hkDevice = (string)it.Value; FillHotkeyResolutions(); }
                };
                flow.Controls.Add(ComboHost(_hkDisplay));
            }

            _hkRes = new ThemedCombo();
            _hkRes.Width = S(170);
            _hkRes.Margin = new Padding(0, S(2), S(8), 0);
            _hkRes.SelectedIndexChanged += delegate { FillHotkeyRates(); };
            flow.Controls.Add(ComboHost(_hkRes));

            _hkHz = new ThemedCombo();
            _hkHz.Width = S(100);
            _hkHz.Margin = new Padding(0, S(2), S(12), 0);
            flow.Controls.Add(ComboHost(_hkHz));

            FlatButton add = new FlatButton(L.T("Dodaj skrót", "Add hotkey"), true);
            add.Margin = new Padding(0, S(1), 0, 0);
            add.Click += delegate { AddHotkey(); };
            flow.Controls.Add(add);
            addRow.Controls.Add(flow);
            FillHotkeyResolutions();

            Label msg = MakeLabel(_hotkeyMessage ?? "", Theme.SemiBold(9.25f), _hotkeyMessage != null ? _hotkeyMessageColor : p.TextMuted);
            msg.Height = S(32);
            msg.TextAlign = ContentAlignment.MiddleLeft;

            SectionHeader hdr = new SectionHeader(L.T("TWOJE SKRÓTY", "YOUR HOTKEYS"),
                L.T("Backspace lub Esc w polu skrótu czyści wpis", "Backspace or Esc in the hotkey field clears it"));
            hdr.Height = S(40);

            // --- lista
            RoundedPanel listHost = new RoundedPanel(p.Card);
            listHost.BorderColor = p.Border;
            listHost.Padding = new Padding(S(4));
            List<HotkeyBinding> bindings = AppSettings.Hotkeys;
            if (bindings.Count == 0)
            {
                Label empty = MakeLabel(L.T("Nie masz jeszcze żadnych skrótów.\nKliknij pole skrótu powyżej, naciśnij np. Ctrl + Alt + 1 i wybierz rozdzielczość.",
                                            "You have no hotkeys yet.\nClick the hotkey field above, press e.g. Ctrl + Alt + 1 and pick a resolution."),
                    Theme.UiFont(9.75f), p.TextMuted);
                empty.TextAlign = ContentAlignment.MiddleCenter;
                empty.Dock = DockStyle.Fill;
                listHost.Controls.Add(empty);
            }
            else
            {
                HotkeyList list = new HotkeyList();
                list.Dock = DockStyle.Fill;
                foreach (HotkeyBinding b in bindings) list.Items.Add(MakeHotkeyRow(b));
                list.RemoveClicked += (s, e) =>
                {
                    List<HotkeyBinding> all = AppSettings.Hotkeys;
                    all.RemoveAll(x => x.Id == e.Row.Binding.Id);
                    AppSettings.Hotkeys = all;
                    HotkeyManager.Reload();
                    SetHotkeyMessage(L.T("Usunięto skrót ", "Removed hotkey ") + e.Row.Binding.KeyText + ".", p.TextMuted);
                    Later(BuildUi);
                };
                listHost.Controls.Add(list);
            }

            // --- stopka
            Panel footer = new BufferedPanel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = S(58);
            footer.BackColor = p.Surface;
            footer.Padding = new Padding(0, S(18), 0, 0);
            FlatButton favs = new FlatButton(L.T("Ctrl + Alt + 1…9 dla ulubionych", "Ctrl + Alt + 1…9 for favorites"), false);
            favs.Dock = DockStyle.Right;
            favs.Enabled = AppSettings.Favorites.Count > 0;
            favs.Click += delegate { AssignFavoriteHotkeys(); };
            Panel gap = new BufferedPanel();
            gap.Width = S(8);
            gap.Dock = DockStyle.Right;
            gap.BackColor = p.Surface;
            FlatButton clear = new FlatButton(L.T("Usuń wszystkie", "Remove all"), false);
            clear.Dock = DockStyle.Right;
            clear.Enabled = bindings.Count > 0;
            clear.Click += delegate
            {
                if (ThemedDialog.Ask(this, L.T("Usunąć wszystkie skróty?", "Remove all hotkeys?"), null,
                        new DialogButton(L.T("Usuń", "Remove"), DialogResult.Yes, true),
                        new DialogButton(L.T("Anuluj", "Cancel"), DialogResult.Cancel, false)) != DialogResult.Yes) return;
                AppSettings.Hotkeys = new List<HotkeyBinding>();
                HotkeyManager.Reload();
                SetHotkeyMessage(L.T("Usunięto wszystkie skróty.", "All hotkeys removed."), p.TextMuted);
                Later(BuildUi);
            };
            Label note = MakeLabel(L.Count(bindings.Count, "skrót", "skróty", "skrótów", "hotkey", "hotkeys"), Theme.UiFont(9f), p.TextMuted);
            note.TextAlign = ContentAlignment.MiddleLeft;
            note.Dock = DockStyle.Fill;
            footer.Controls.Add(note);
            footer.Controls.Add(clear);
            footer.Controls.Add(gap);
            footer.Controls.Add(favs);

            Stack(panel, listHost, BuildOverlayCard(), Spacer(S(16), p.Surface), intro, addRow, msg, hdr);
            panel.Controls.Add(footer);
            return panel;
        }

        // Panel przycinający jasną ramkę listy rozwijanej (styl Flat zawsze ją rysuje).
        private static Control ComboHost(ThemedCombo combo)
        {
            Panel host = new BufferedPanel();
            host.BackColor = Theme.Current.Card;
            host.Margin = combo.Margin;
            host.Size = new Size(combo.Width, combo.Height - 2);
            combo.Margin = Padding.Empty;
            combo.SetBounds(-1, -1, combo.Width + 2, combo.Height);
            host.Controls.Add(combo);
            host.Height = combo.Height - 2;
            return host;
        }

        // Karta ustawienia skrótu nakładki z ulubionymi.
        private Control BuildOverlayCard()
        {
            Palette p = Theme.Current;
            RoundedPanel card = new RoundedPanel(p.AccentSoft);
            card.BorderColor = Theme.Blend(p.AccentSoft, p.Accent, 0.35f);
            card.Height = S(92);
            card.Width = S(900);

            int om, ov;
            AppSettings.GetOverlayHotkey(out om, out ov);
            string status = ov == 0 ? L.T("Wyłączony", "Disabled")
                : (HotkeyManager.IsOverlayFailed ? L.T("Zajęty przez inny program", "Taken by another app") : L.T("Aktywny", "Active"));
            Color statusColor = ov == 0 ? p.TextMuted : (HotkeyManager.IsOverlayFailed ? p.Danger : p.Success);

            Label title = MakeLabel(L.T("Nakładka z ulubionymi", "Favorites overlay"), Theme.SemiBold(11f), p.Text);
            Label desc = MakeLabel(L.T("Kafelki ulubionych na środku ekranu: mysz, strzałki, Tab, Enter.",
                                       "Favorite tiles in the middle of the screen: mouse, arrows, Tab, Enter."),
                                   Theme.UiFont(8.75f), p.TextMuted);
            Label st = MakeLabel(status, Theme.SemiBold(8.75f), statusColor);

            HotkeyBox box = new HotkeyBox();
            box.Mods = ov == 0 ? 0 : om;
            box.Vk = ov;
            box.Width = S(200);
            FlatButton save = new FlatButton(L.T("Zapisz", "Save"), true);
            save.Width = S(96);
            FlatButton show = new FlatButton(L.T("Pokaż", "Show"), false);
            show.Width = S(96);

            save.Click += delegate
            {
                bool fKey = box.Vk >= (int)Keys.F1 && box.Vk <= (int)Keys.F24;
                if (box.Vk != 0 && box.Mods == 0 && !fKey)
                {
                    SetHotkeyMessage(L.T("Dodaj klawisz Ctrl, Alt, Shift albo Win - sam klawisz kolidowałby z pisaniem.",
                                         "Add Ctrl, Alt, Shift or Win - a single key would clash with typing."), p.Danger);
                    Later(BuildUi);
                    return;
                }
                string id = box.Mods + "+" + box.Vk;
                if (box.Vk != 0 && AppSettings.Hotkeys.Any(b => b.Id == id))
                {
                    SetHotkeyMessage(L.T("Ta kombinacja jest już przypisana do rozdzielczości poniżej.", "This combination is already assigned to a resolution below."), p.Danger);
                    Later(BuildUi);
                    return;
                }
                AppSettings.SetOverlayHotkey(box.Vk == 0 ? 0 : box.Mods, box.Vk);
                HotkeyManager.Resume();
                HotkeyManager.Reload();
                if (box.Vk == 0)
                    SetHotkeyMessage(L.T("Skrót nakładki wyłączony. Nakładkę otworzysz nadal z menu w trayu.", "Overlay hotkey disabled. You can still open the overlay from the tray menu."), p.TextMuted);
                else if (HotkeyManager.IsActive && HotkeyManager.IsOverlayFailed)
                    SetHotkeyMessage(AppSettings.OverlayHotkeyText + L.T(" jest zajęty przez inny program. Wybierz inną kombinację.", " is taken by another app. Pick a different combination."), p.Warning);
                else
                    SetHotkeyMessage(L.T("Nakładka otwiera się teraz skrótem ", "The overlay now opens with ") + AppSettings.OverlayHotkeyText + ".", p.Success);
                Later(BuildUi);
            };
            show.Click += delegate
            {
                OverlayForm.Toggle((d, w, h, hz) => Later(delegate
                {
                    _changing = true;
                    try { ModeChanger.Change(this, d, w, h, hz); }
                    finally { _changing = false; }
                    RefreshAll();
                }));
            };

            card.Controls.Add(title);
            card.Controls.Add(desc);
            card.Controls.Add(st);
            card.Controls.Add(box);
            card.Controls.Add(save);
            card.Controls.Add(show);

            EventHandler layout = delegate
            {
                int pad = S(18);
                int right = card.Width - pad;
                show.Location = new Point(right - show.Width, (card.Height - show.Height) / 2);
                save.Location = new Point(show.Left - S(8) - save.Width, show.Top);
                box.Location = new Point(save.Left - S(10) - box.Width, (card.Height - box.Height) / 2);
                int textW = Math.Max(0, box.Left - pad - S(16));
                title.SetBounds(pad, S(14), textW, S(24));
                desc.SetBounds(pad, S(40), textW, S(20));
                st.SetBounds(pad, S(62), textW, S(18));
            };
            card.Resize += layout;
            layout(null, EventArgs.Empty);
            return card;
        }
        private DisplayInfo HotkeyDisplay
        {
            get { return _displays.FirstOrDefault(d => d.DeviceName == _hkDevice) ?? Selected; }
        }

        private void FillHotkeyResolutions()
        {
            if (_hkRes == null) return;
            DisplayInfo d = HotkeyDisplay;
            _hkRes.Items.Clear();
            if (d == null) return;
            int sel = 0;
            foreach (ResolutionOption o in DisplayManager.Options(d, AppSettings.GpuScaling))
            {
                bool native = o.Width == d.Native.Width && o.Height == d.Native.Height;
                _hkRes.Items.Add(new ComboItem(DisplayMode.Format(o.Width, o.Height) + (native ? "  (" + L.T("natywna", "native") + ")" : ""), o));
                if (o.Width == d.Current.Width && o.Height == d.Current.Height) sel = _hkRes.Items.Count - 1;
            }
            if (_hkRes.Items.Count > 0) _hkRes.SelectedIndex = sel;
        }

        private void FillHotkeyRates()
        {
            if (_hkHz == null || _hkRes == null) return;
            ComboItem it = _hkRes.SelectedItem as ComboItem;
            _hkHz.Items.Clear();
            if (it == null) return;
            ResolutionOption o = (ResolutionOption)it.Value;
            DisplayInfo d = HotkeyDisplay;
            int sel = 0;
            foreach (int r in o.Rates)
            {
                _hkHz.Items.Add(new ComboItem(r + " Hz", r));
                if (d != null && r == d.Current.Frequency) sel = _hkHz.Items.Count - 1;
            }
            if (_hkHz.Items.Count > 0) _hkHz.SelectedIndex = sel;
        }

        private HotkeyRow MakeHotkeyRow(HotkeyBinding b)
        {
            Palette p = Theme.Current;
            HotkeyRow row = new HotkeyRow();
            row.Binding = b;
            row.Target = DisplayMode.Format(b.Width, b.Height) + " @ " + b.Hz + " Hz";
            DisplayInfo d = b.Device != null ? _displays.FirstOrDefault(x => x.DeviceName == b.Device) : null;
            DisplayInfo primary = _displays.FirstOrDefault(x => x.IsPrimary) ?? _displays.FirstOrDefault();
            row.Monitor = d != null ? d.MonitorName : (primary != null ? primary.MonitorName : "\u2014");
            if (HotkeyManager.IsFailed(b))
            {
                row.Status = L.T("Zajęty przez inny program - wybierz inną kombinację", "Taken by another app - pick a different combination");
                row.StatusColor = p.Danger;
            }
            else if (b.Device != null && d == null)
            {
                row.Status = L.T("Monitor niepodłączony - zadziała na głównym", "Display not connected - will use the primary one");
                row.StatusColor = p.Warning;
            }
            else
            {
                row.Status = L.T("Aktywny", "Active");
                row.StatusColor = p.Success;
            }
            return row;
        }

        private void SetHotkeyMessage(string text, Color color)
        {
            _hotkeyMessage = text;
            _hotkeyMessageColor = color;
        }

        private void AddHotkey()
        {
            Palette p = Theme.Current;
            ComboItem res = _hkRes != null ? _hkRes.SelectedItem as ComboItem : null;
            ComboItem hz = _hkHz != null ? _hkHz.SelectedItem as ComboItem : null;
            if (_hkBox == null || _hkBox.Vk == 0)
            {
                SetHotkeyMessage(L.T("Kliknij pole skrótu i naciśnij kombinację klawiszy.", "Click the hotkey field and press a key combination."), p.Danger);
                Later(BuildUi);
                return;
            }
            bool fKey = _hkBox.Vk >= (int)Keys.F1 && _hkBox.Vk <= (int)Keys.F24;
            if (_hkBox.Mods == 0 && !fKey)
            {
                SetHotkeyMessage(L.T("Dodaj klawisz Ctrl, Alt, Shift albo Win - sam klawisz kolidowałby z pisaniem.",
                                     "Add Ctrl, Alt, Shift or Win - a single key would clash with typing."), p.Danger);
                Later(BuildUi);
                return;
            }
            if (res == null || hz == null) return;

            ResolutionOption o = (ResolutionOption)res.Value;
            HotkeyBinding b = new HotkeyBinding();
            b.Mods = _hkBox.Mods;
            b.Vk = _hkBox.Vk;
            b.Device = _hkDevice;
            b.Width = o.Width;
            b.Height = o.Height;
            b.Hz = (int)hz.Value;

            List<HotkeyBinding> all = AppSettings.Hotkeys;
            HotkeyBinding existing = all.FirstOrDefault(x => x.Id == b.Id);
            if (existing != null) all.Remove(existing);
            all.Add(b);
            AppSettings.Hotkeys = all;
            HotkeyManager.Resume();
            HotkeyManager.Reload();

            if (HotkeyManager.IsActive && HotkeyManager.IsFailed(b))
                SetHotkeyMessage(b.KeyText + L.T(" jest zajęty przez inny program. Wybierz inną kombinację.", " is taken by another app. Pick a different combination."), p.Warning);
            else
                SetHotkeyMessage((existing != null ? L.T("Zmieniono skrót ", "Updated hotkey ") : L.T("Dodano skrót ", "Added hotkey ")) +
                                 b.KeyText + "  \u2192  " + DisplayMode.Format(b.Width, b.Height) + " @ " + b.Hz + " Hz", p.Success);
            Later(BuildUi);
        }

        // Ctrl + Alt + 1…9 dla kolejnych ulubionych rozdzielczości wybranego ekranu.
        private void AssignFavoriteHotkeys()
        {
            Palette p = Theme.Current;
            DisplayInfo d = HotkeyDisplay;
            if (d == null) return;
            HashSet<string> fav = new HashSet<string>(AppSettings.Favorites);
            List<ResolutionOption> options = DisplayManager.Options(d, AppSettings.GpuScaling).Where(o => fav.Contains(o.Key)).Take(9).ToList();
            List<HotkeyBinding> all = AppSettings.Hotkeys;
            int n = 0;
            foreach (ResolutionOption o in options)
            {
                HotkeyBinding b = new HotkeyBinding();
                b.Mods = HotkeyBinding.MOD_CONTROL | HotkeyBinding.MOD_ALT;
                b.Vk = (int)Keys.D1 + n;
                b.Device = d.DeviceName;
                b.Width = o.Width;
                b.Height = o.Height;
                b.Hz = o.Rates.Contains(d.Current.Frequency) ? d.Current.Frequency : o.Rates.Max();
                all.RemoveAll(x => x.Id == b.Id);
                all.Add(b);
                n++;
            }
            AppSettings.Hotkeys = all;
            HotkeyManager.Reload();
            SetHotkeyMessage(L.T("Przypisano ", "Assigned ") + L.Count(n, "skrót", "skróty", "skrótów", "hotkey", "hotkeys") +
                             L.T(" do ulubionych (Ctrl + Alt + 1…", " to favorites (Ctrl + Alt + 1…") + n + ").", p.Success);
            Later(BuildUi);
        }

        // ================================================================== Ekran: sprzęt

        private Control BuildHardwarePage()
        {
            Palette p = Theme.Current;
            List<InfoPanel> cards = new List<InfoPanel>();

            foreach (DisplayInfo d in _displays)
            {
                EdidInfo e = SystemInfo.ReadEdid(d.MonitorDevicePath);
                InfoPanel c = new InfoPanel();
                c.Title = d.MonitorName;
                c.Subtitle = L.T("Monitor", "Display") + " \u00B7 " + L.T("ekran ", "screen ") + d.Number + (d.IsPrimary ? " (" + L.T("główny", "primary") + ")" : "") +
                             (e != null ? " \u00B7 " + e.ManufacturerId + e.ProductCode : "");
                Add(c, L.T("Producent", "Manufacturer"), e != null ? e.Manufacturer : "\u2014");
                Add(c, L.T("Model (EDID)", "Model (EDID)"), e != null && !string.IsNullOrEmpty(e.Name) ? e.Name : "\u2014");
                Add(c, L.T("Numer seryjny", "Serial number"), e != null && !string.IsNullOrEmpty(e.Serial) ? e.Serial : "\u2014");
                Add(c, L.T("Data produkcji", "Manufactured"), e != null && e.Year > 1990
                    ? (e.Week > 0 && e.Week <= 53 ? L.T("tydzień ", "week ") + e.Week + " / " : "") + e.Year : "\u2014");
                Add(c, L.T("Rozmiar ekranu", "Screen size"), e != null && e.DiagonalInches > 0
                    ? e.DiagonalInches.ToString("0.#", CultureInfo.CurrentCulture) + "\"  \u00B7  " + e.WidthCm + " \u00D7 " + e.HeightCm + " cm" : "\u2014");
                Add(c, L.T("Złącze", "Connection"), d.Connection);
                Add(c, L.T("Natywna rozdzielczość", "Native resolution"), d.Native.ResolutionText + "  \u00B7  " + DisplayMode.Aspect(d.Native.Width, d.Native.Height));
                Add(c, L.T("Maks. odświeżanie", "Max refresh rate"), d.MaxFrequency + " Hz");
                Add(c, L.T("Tryb bazowy (EDID)", "Base mode (EDID)"), e != null && e.NativeWidth > 0
                    ? DisplayMode.Format(e.NativeWidth, e.NativeHeight) + " @ " + e.NativeRefresh.ToString("0.##", CultureInfo.CurrentCulture) + " Hz" : "\u2014");
                Add(c, L.T("Sygnał do monitora", "Signal to monitor"), d.SignalWidth > 0
                    ? DisplayMode.Format(d.SignalWidth, d.SignalHeight) + " @ " + d.ExactRefresh.ToString("0.00", CultureInfo.CurrentCulture) + " Hz" : "\u2014");
                Add(c, L.T("Rozdzielczość pulpitu", "Desktop resolution"), d.Current.ResolutionText);
                Add(c, L.T("Skalowanie obrazu", "Image scaling"), d.ScalingText);
                Add(c, L.T("Skalowanie Windows (DPI)", "Windows scaling (DPI)"), d.ScalePercent + "%");
                Add(c, L.T("Orientacja", "Orientation"), d.OrientationText);
                Add(c, L.T("Wersja EDID", "EDID version"), e != null ? e.Version : "\u2014");
                Add(c, L.T("Urządzenie", "Device"), d.DeviceName.Replace(@"\\.\", "") + "  \u00B7  " + d.AdapterName);
                c.FitHeight();
                cards.Add(c);
            }

            bool nv = NvModes.IsAvailable();
            foreach (GpuInfo g in SystemInfo.GetGpus())
            {
                InfoPanel c = new InfoPanel();
                c.Title = g.Name;
                c.Subtitle = L.T("Karta graficzna", "Graphics card") + (g.Vendor.Length > 0 ? " \u00B7 " + g.Vendor : "");
                Add(c, L.T("Wersja sterownika", "Driver version"), g.DriverVersionFriendly != null ? g.DriverVersionFriendly + "  (" + g.DriverVersion + ")" : g.DriverVersion);
                Add(c, L.T("Data sterownika", "Driver date"), g.DriverDate ?? "\u2014");
                Add(c, L.T("Pamięć (VRAM)", "Memory (VRAM)"), SystemInfo.FormatBytes(g.MemoryBytes));
                Add(c, L.T("Procesor graficzny", "GPU"), g.VideoProcessor.Length > 0 ? g.VideoProcessor : "\u2014");
                Add(c, L.T("Producent", "Vendor"), g.Vendor.Length > 0 ? g.Vendor : "\u2014");
                string ids = g.PnpId;
                int amp = ids.IndexOf("&SUBSYS", StringComparison.OrdinalIgnoreCase);
                if (ids.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase)) ids = ids.Substring(4);
                if (amp > 4) ids = ids.Substring(0, amp - 4);
                Add(c, L.T("Identyfikator PCI", "PCI ID"), ids.Length > 0 ? ids : "\u2014");
                Add(c, L.T("Własne rozdzielczości", "Custom resolutions"),
                    g.PnpId.IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) >= 0 && nv ? L.T("obsługiwane (tylko NVIDIA)", "supported (NVIDIA only)") : L.T("nieobsługiwane (tylko NVIDIA)", "not supported (NVIDIA only)"));
                Add(c, L.T("Skalowanie GPU (natywny sygnał)", "GPU scaling (native signal)"), L.T("obsługiwane (DisplayConfig)", "supported (DisplayConfig)"));
                Add(c, L.T("Monitory", "Displays"), _displays.Count(d => d.AdapterName == g.Name).ToString());
                c.FitHeight();
                cards.Add(c);
            }

            InfoPanel sys = new InfoPanel();
            sys.Title = L.T("System", "System");
            sys.Subtitle = Environment.MachineName;
            Add(sys, "Windows", SystemInfo.WindowsVersion());
            Add(sys, L.T("Monitory", "Displays"), _displays.Count.ToString());
            Add(sys, L.T("Wersja aplikacji", "App version"), AppInfo.Name + " " + Version);
            sys.FitHeight();
            cards.Add(sys);

            // --- pasek z przyciskiem kopiowania
            Panel bar = new BufferedPanel();
            bar.Height = S(38);
            bar.BackColor = p.Background;
            FlatButton copy = new FlatButton(L.T("Kopiuj do schowka", "Copy to clipboard"), false);
            copy.Dock = DockStyle.Right;
            Label copied = MakeLabel("", Theme.SemiBold(9f), p.Success);
            copied.TextAlign = ContentAlignment.MiddleRight;
            copied.Dock = DockStyle.Fill;
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(CardsToText(cards));
                    copied.Text = L.T("Skopiowano  ", "Copied  ");
                }
                catch { }
            };
            bar.Controls.Add(copied);
            bar.Controls.Add(copy);

            List<Control> all = new List<Control> { bar };
            all.AddRange(cards.Cast<Control>());
            return ScrollStack(all.ToArray());
        }

        private static void Add(InfoPanel c, string key, string value)
        {
            c.Items.Add(new KeyValuePair<string, string>(key, value ?? "\u2014"));
        }

        private static string CardsToText(List<InfoPanel> cards)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(AppInfo.Name + " " + Version);
            foreach (InfoPanel c in cards)
            {
                sb.AppendLine();
                sb.AppendLine("## " + c.Title + "  (" + c.Subtitle + ")");
                foreach (KeyValuePair<string, string> kv in c.Items) sb.AppendLine(kv.Key + ": " + kv.Value);
            }
            return sb.ToString();
        }

        // ================================================================== Opcje: konfiguracja

        private Control BuildConfigSection()
        {
            FlatButton export = new FlatButton(L.T("Eksportuj…", "Export…"), false);
            export.Click += delegate { ExportConfig(); };
            FlatButton import = new FlatButton(L.T("Importuj…", "Import…"), false);
            import.Click += delegate { ImportConfig(); };

            return OptionSection(L.T("Konfiguracja", "Configuration"),
                OptionRow(L.T("Eksportuj do pliku", "Export to file"),
                    L.T("Wszystkie ustawienia, ulubione, skróty klawiszowe i własne rozdzielczości w jednym pliku JSON",
                        "All settings, favorites, hotkeys and custom resolutions in one JSON file"), export),
                OptionRow(L.T("Importuj z pliku", "Import from file"),
                    L.T("Odtwarza konfigurację z pliku. Własne rozdzielczości trzeba potem zapisać w sterowniku.",
                        "Restores the configuration from a file. Custom resolutions then need to be saved to the driver."), import));
        }

        private void ExportConfig()
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = L.T("Konfiguracja (*.json)|*.json", "Configuration (*.json)|*.json");
                dlg.FileName = "ResolutionTray-config-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json";
                dlg.Title = L.T("Eksportuj konfigurację", "Export configuration");
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    ConfigFile.Export(dlg.FileName);
                    ThemedDialog.Info(this, L.T("Wyeksportowano konfigurację", "Configuration exported"), dlg.FileName);
                }
                catch (Exception ex)
                {
                    ThemedDialog.Info(this, L.T("Nie udało się zapisać pliku", "Could not save the file"), ex.Message);
                }
            }
        }

        private void ImportConfig()
        {
            string path;
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Filter = L.T("Konfiguracja (*.json)|*.json|Wszystkie pliki (*.*)|*.*", "Configuration (*.json)|*.json|All files (*.*)|*.*");
                dlg.Title = L.T("Importuj konfigurację", "Import configuration");
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                path = dlg.FileName;
            }
            if (ThemedDialog.Ask(this, L.T("Zastąpić obecną konfigurację?", "Replace the current configuration?"),
                    L.T("Ustawienia, ulubione, skróty i lista własnych rozdzielczości zostaną zastąpione danymi z pliku.",
                        "Settings, favorites, hotkeys and the custom resolution list will be replaced with the data from the file."),
                    new DialogButton(L.T("Importuj", "Import"), DialogResult.Yes, true),
                    new DialogButton(L.T("Anuluj", "Cancel"), DialogResult.Cancel, false)) != DialogResult.Yes) return;

            int count;
            try { count = ConfigFile.Import(path); }
            catch (Exception ex)
            {
                ThemedDialog.Info(this, L.T("Nie udało się zaimportować", "Import failed"), ex.Message);
                return;
            }

            // Zastosuj od razu: motyw, język, skróty.
            HotkeyManager.Reload();
            Theme.SetMode(AppSettings.Theme);
            L.Set(AppSettings.Language);

            List<string> customs = AppSettings.CustomResolutions;
            HashSet<string> present = NvModes.IsAvailable() ? NvModes.ReadPresent() : new HashSet<string>();
            int missing = customs.Count(x => !present.Contains(x));
            string text = L.T("Zaimportowano ustawienia: ", "Imported settings: ") + count + ".";
            if (missing > 0)
                text += "\n\n" + L.T("Własne rozdzielczości, których nie ma jeszcze w sterowniku: ", "Custom resolutions not yet in the driver: ") + missing +
                        L.T(". Zapisz je w sekcji „Własne rozdzielczości”.", ". Save them in the Custom resolutions section.");
            ThemedDialog.Info(this, L.T("Zaimportowano konfigurację", "Configuration imported"), text);
            if (missing > 0) _page = Page.Custom;
            Later(RefreshAll);
        }
    }
}
