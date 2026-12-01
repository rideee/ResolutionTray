using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ResolutionTray
{
    internal sealed class TrayApp : ApplicationContext
    {
        private readonly NotifyIcon _icon;
        private readonly ContextMenuStrip _menu;
        private readonly Control _invoker;
        private readonly RegisteredWaitHandle _showWait;
        private MainForm _main;

        public TrayApp(bool showWindow, EventWaitHandle showEvent)
        {
            ToolStripManager.Renderer = new ThemedMenuRenderer();

            _invoker = new Control();
            _invoker.CreateControl();

            _menu = new ContextMenuStrip();
            _menu.ShowCheckMargin = true;
            _menu.ShowImageMargin = false;
            _menu.Font = Theme.UiFont(9.75f);
            _menu.Opening += delegate { BuildMenu(); };
            _menu.HandleCreated += delegate { Theme.RoundCorners(_menu.Handle); };

            _icon = new NotifyIcon();
            _icon.Icon = LoadAppIcon(SystemInformation.SmallIconSize);
            _icon.ContextMenuStrip = _menu;   // prawy klik
            _icon.Visible = true;
            _icon.MouseDoubleClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowMain(); };

            BuildMenu();
            UpdateTooltip();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            Theme.Changed += OnThemeChanged;

            // Globalne skróty klawiszowe.
            HotkeyManager.Triggered += OnHotkey;
            HotkeyManager.OverlayTriggered += ShowOverlay;
            HotkeyManager.Init();

            // Druga kopia programu (np. ponowne uruchomienie .exe) prosi o pokazanie okna.
            if (showEvent != null)
            {
                _showWait = ThreadPool.RegisterWaitForSingleObject(showEvent, delegate
                {
                    try { _invoker.BeginInvoke((MethodInvoker)ShowMain); } catch { }
                }, null, -1, false);
            }

            if (showWindow) ShowMain();
        }

        public static Icon LoadAppIcon(Size size)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                {
                    if (s != null) return new Icon(s, size);
                }
            }
            catch { }
            return SystemIcons.Application;
        }

        public void ShowMain()
        {
            if (_main == null || _main.IsDisposed)
            {
                _main = new MainForm();
                _main.FormClosed += delegate { _main = null; };
                _main.Show();
            }
            else
            {
                if (_main.WindowState == FormWindowState.Minimized) _main.WindowState = FormWindowState.Normal;
                _main.Show();
            }
            _main.Activate();
            _main.BringToFront();
        }

        // Nakładka z ulubionymi (skrót albo menu).
        public void ShowOverlay()
        {
            OverlayForm.Toggle((d, w, h, hz) =>
            {
                _invoker.BeginInvoke((MethodInvoker)delegate { ModeChanger.Change(null, d, w, h, hz); UpdateTooltip(); });
            });
        }

        private void OnHotkey(HotkeyBinding b)
        {
            List<DisplayInfo> displays = DisplayManager.GetDisplays();
            DisplayInfo d = (b.Device != null ? displays.FirstOrDefault(x => x.DeviceName == b.Device) : null)
                            ?? displays.FirstOrDefault(x => x.IsPrimary) ?? displays.FirstOrDefault();
            if (d == null) return;
            ModeChanger.Change(null, d, b.Width, b.Height, b.Hz);
            UpdateTooltip();
        }

        private void OnThemeChanged(object sender, EventArgs e)
        {
            _menu.Invalidate();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            UpdateTooltip();
        }

        private void UpdateTooltip()
        {
            List<DisplayInfo> displays = DisplayManager.GetDisplays();
            DisplayInfo d = displays.FirstOrDefault();
            string mode = d != null ? d.Current.FullText : DisplayManager.GetCurrentMode(null).FullText;
            string text = AppInfo.Name + "\n" + mode;
            _icon.Text = text.Length > 63 ? text.Substring(0, 63) : text;
        }

        // ---------------------------------------------------------- Menu

        private static ToolStripMenuItem Item(string text, EventHandler onClick)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Padding = new Padding(0, Theme.S(3), 0, Theme.S(3));
            if (onClick != null) item.Click += onClick;
            return item;
        }

        private static ToolStripLabel Header(string text)
        {
            ToolStripLabel header = new ToolStripLabel(text);
            header.Font = Theme.UiFont(8.25f, FontStyle.Bold);
            header.Padding = new Padding(0, Theme.S(2), 0, Theme.S(2));
            return header;
        }

        private static void PrepareDropDown(ToolStripMenuItem parent)
        {
            ToolStripDropDownMenu dd = (ToolStripDropDownMenu)parent.DropDown;
            dd.ShowCheckMargin = true;
            dd.ShowImageMargin = false;
            dd.Font = Theme.UiFont(9.75f);
            dd.HandleCreated += delegate { Theme.RoundCorners(dd.Handle); };
        }

        private void BuildMenu()
        {
            _menu.SuspendLayout();
            foreach (ToolStripItem old in _menu.Items.Cast<ToolStripItem>().ToList()) old.Dispose();
            _menu.Items.Clear();

            ToolStripMenuItem open = Item(L.T("Otwórz ", "Open ") + AppInfo.Name, delegate { ShowMain(); });
            open.Font = Theme.UiFont(9.75f, FontStyle.Bold);
            _menu.Items.Add(open);
            string ovKey = AppSettings.OverlayHotkeyText;
            _menu.Items.Add(Item(L.T("Nakładka z ulubionymi", "Favorites overlay") + (ovKey.Length > 0 ? "   (" + ovKey + ")" : ""),
                delegate { _invoker.BeginInvoke((MethodInvoker)ShowOverlay); }));
            _menu.Items.Add(new ToolStripSeparator());

            List<DisplayInfo> displays = DisplayManager.GetDisplays();
            if (displays.Count <= 1)
            {
                AddDisplayItems(_menu.Items, displays.Count == 1 ? displays[0] : null);
            }
            else
            {
                foreach (DisplayInfo d in displays)
                {
                    ToolStripMenuItem sub = Item(L.T("Ekran ", "Display ") + d.Number + ": " + d.MonitorName + "   (" + d.Current.FullText + ")", null);
                    if (d.IsPrimary) sub.Font = Theme.UiFont(9.75f, FontStyle.Bold);
                    PrepareDropDown(sub);
                    AddDisplayItems(sub.DropDownItems, d);
                    _menu.Items.Add(sub);
                }
            }

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem gpuItem = Item(L.T("Zawsze natywny sygnał (skalowanie GPU)", "Always native signal (GPU scaling)"),
                delegate { AppSettings.GpuScaling = !AppSettings.GpuScaling; });
            gpuItem.Checked = AppSettings.GpuScaling;
            _menu.Items.Add(gpuItem);

            ToolStripMenuItem scaling = Item(L.T("Skalowanie obrazu", "Image scaling"), null);
            PrepareDropDown(scaling);
            AddScalingItem(scaling, L.T("Z zachowaniem proporcji", "Keep aspect ratio"), NativeMethods.DISPLAYCONFIG_SCALING_ASPECTRATIOCENTEREDMAX);
            AddScalingItem(scaling, L.T("Rozciągnięty", "Stretched"), NativeMethods.DISPLAYCONFIG_SCALING_STRETCHED);
            AddScalingItem(scaling, L.T("Wyśrodkowany (bez skalowania)", "Centered (no scaling)"), NativeMethods.DISPLAYCONFIG_SCALING_CENTERED);
            scaling.Enabled = AppSettings.GpuScaling;
            _menu.Items.Add(scaling);

            ToolStripMenuItem options = Item(L.T("Opcje…", "Options…"), delegate { ShowMain(); if (_main != null) _main.ShowPage(ResolutionTray.MainForm.Page.Options); });
            _menu.Items.Add(options);

            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(Item(L.T("Zamknij", "Exit"), delegate { ExitThread(); }));

            _menu.ResumeLayout();
        }

        private static void AddScalingItem(ToolStripMenuItem parent, string text, uint mode)
        {
            ToolStripMenuItem item = Item(text, delegate { ModeChanger.SetScaling(null, mode); });
            item.Checked = AppSettings.ScalingMode == mode;
            parent.DropDownItems.Add(item);
        }

        private ToolStripMenuItem ResolutionItem(DisplayInfo display, ResolutionOption o, HashSet<string> favorites, HashSet<string> custom, bool showHeart)
        {
            DisplayMode current = display.Current;
            bool isNative = o.Width == display.Native.Width && o.Height == display.Native.Height;
            string label = DisplayMode.Format(o.Width, o.Height);
            List<string> tags = new List<string>();
            if (isNative) tags.Add(L.T("natywna", "native"));
            if (custom.Contains(o.Key)) tags.Add(L.T("własna", "custom"));
            if (tags.Count > 0) label += "   · " + string.Join(", ", tags);
            if (showHeart && favorites.Contains(o.Key)) label += "   ♥";

            ToolStripMenuItem item = Item(label, null);
            bool isCurrent = o.Width == current.Width && o.Height == current.Height;
            item.Checked = isCurrent;
            if (isCurrent) item.Font = Theme.UiFont(9.75f, FontStyle.Bold);

            // Zachowaj bieżące odświeżanie, jeśli dostępne; w przeciwnym razie najwyższe.
            int hz = o.Rates.Contains(current.Frequency) ? current.Frequency : o.Rates.Max();
            int w = o.Width, h = o.Height;
            item.Click += delegate { ModeChanger.Change(null, display, w, h, hz); UpdateTooltip(); };
            return item;
        }

        private void AddDisplayItems(ToolStripItemCollection items, DisplayInfo display)
        {
            if (display == null)
            {
                items.Add(new ToolStripLabel(L.T("Nie wykryto monitora", "No display detected")));
                return;
            }
            DisplayMode current = display.Current;
            bool gpu = AppSettings.GpuScaling;
            List<ResolutionOption> options = DisplayManager.Options(display, gpu);
            HashSet<string> favorites = new HashSet<string>(AppSettings.Favorites);
            HashSet<string> custom = new HashSet<string>(AppSettings.CustomResolutions);

            // Gdy są ulubione: tylko ulubione + natywna, reszta w podmenu.
            bool favoritesOnly = AppSettings.TrayFavoritesOnly && options.Any(o => favorites.Contains(o.Key));
            if (favoritesOnly)
            {
                items.Add(Header(L.T("ULUBIONE", "FAVORITES")));
                foreach (ResolutionOption o in options.Where(o => favorites.Contains(o.Key) ||
                         (o.Width == display.Native.Width && o.Height == display.Native.Height)))
                    items.Add(ResolutionItem(display, o, favorites, custom, false));

                ToolStripMenuItem all = Item(L.T("Wszystkie rozdzielczości", "All resolutions"), null);
                PrepareDropDown(all);
                foreach (ResolutionOption o in options) all.DropDownItems.Add(ResolutionItem(display, o, favorites, custom, true));
                items.Add(all);
            }
            else
            {
                items.Add(Header(gpu
                    ? L.T("ROZDZIELCZOŚĆ", "RESOLUTION") + "  ·  " + L.T("sygnał ", "signal ") + display.Native.ResolutionText
                    : L.T("ROZDZIELCZOŚĆ", "RESOLUTION")));
                foreach (ResolutionOption o in options) items.Add(ResolutionItem(display, o, favorites, custom, true));
            }

            items.Add(new ToolStripSeparator());

            ResolutionOption cur = options.FirstOrDefault(o => o.Width == current.Width && o.Height == current.Height);
            List<int> rates = cur != null ? cur.Rates : new List<int> { current.Frequency };
            ToolStripMenuItem hzMenu = Item(L.T("Odświeżanie: ", "Refresh rate: ") + current.Frequency + " Hz", null);
            PrepareDropDown(hzMenu);
            foreach (int rate in rates)
            {
                int r = rate;
                ToolStripMenuItem hzItem = Item(rate + " Hz", delegate { ModeChanger.Change(null, display, current.Width, current.Height, r); UpdateTooltip(); });
                hzItem.Checked = rate == current.Frequency;
                if (hzItem.Checked) hzItem.Font = Theme.UiFont(9.75f, FontStyle.Bold);
                hzMenu.DropDownItems.Add(hzItem);
            }
            items.Add(hzMenu);
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            Theme.Changed -= OnThemeChanged;
            HotkeyManager.Triggered -= OnHotkey;
            HotkeyManager.OverlayTriggered -= ShowOverlay;
            HotkeyManager.Shutdown();
            if (_showWait != null) _showWait.Unregister(null);
            if (_main != null && !_main.IsDisposed) _main.Close();
            _icon.Visible = false;
            _icon.Dispose();
            _menu.Dispose();
            _invoker.Dispose();
            base.ExitThreadCore();
        }
    }
}
