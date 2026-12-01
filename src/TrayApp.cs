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
            DisplayMode m = DisplayManager.GetCurrentMode(null);
            string text = "ResolutionTray\n" + m.FullText;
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

            ToolStripMenuItem open = Item("Otwórz ResolutionTray", delegate { ShowMain(); });
            open.Font = Theme.UiFont(9.75f, FontStyle.Bold);
            _menu.Items.Add(open);
            _menu.Items.Add(new ToolStripSeparator());

            List<DisplayInfo> displays = DisplayManager.GetDisplays();
            HashSet<string> custom = new HashSet<string>(AppSettings.CustomResolutions);
            if (displays.Count <= 1)
            {
                DisplayInfo d = displays.Count == 1 ? displays[0] : null;
                AddDisplayItems(_menu.Items, d, custom);
            }
            else
            {
                foreach (DisplayInfo d in displays)
                {
                    ToolStripMenuItem sub = Item("Ekran " + d.Number + ": " + d.MonitorName + "   (" + d.Current.FullText + ")", null);
                    if (d.IsPrimary) sub.Font = Theme.UiFont(9.75f, FontStyle.Bold);
                    PrepareDropDown(sub);
                    AddDisplayItems(sub.DropDownItems, d, custom);
                    _menu.Items.Add(sub);
                }
            }

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem gpuItem = Item("Zawsze natywny sygnał (skalowanie GPU)", delegate { AppSettings.GpuScaling = !AppSettings.GpuScaling; });
            gpuItem.Checked = AppSettings.GpuScaling;
            _menu.Items.Add(gpuItem);

            ToolStripMenuItem scaling = Item("Skalowanie obrazu", null);
            PrepareDropDown(scaling);
            AddScalingItem(scaling, "Z zachowaniem proporcji", NativeMethods.DISPLAYCONFIG_SCALING_ASPECTRATIOCENTEREDMAX);
            AddScalingItem(scaling, "Rozciągnięty", NativeMethods.DISPLAYCONFIG_SCALING_STRETCHED);
            AddScalingItem(scaling, "Wyśrodkowany (bez skalowania)", NativeMethods.DISPLAYCONFIG_SCALING_CENTERED);
            scaling.Enabled = AppSettings.GpuScaling;
            _menu.Items.Add(scaling);

            ToolStripMenuItem confirm = Item("Pytaj o potwierdzenie zmian", delegate { AppSettings.AskConfirmation = !AppSettings.AskConfirmation; });
            confirm.Checked = AppSettings.AskConfirmation;
            _menu.Items.Add(confirm);

            ToolStripMenuItem autostart = Item("Uruchamiaj razem z Windows", delegate
            {
                try { AppSettings.AutoStart = !AppSettings.AutoStart; }
                catch (Exception ex) { ThemedDialog.Info(null, "Autostart", "Nie udało się zmienić autostartu: " + ex.Message); }
            });
            autostart.Checked = AppSettings.AutoStart;
            _menu.Items.Add(autostart);

            ToolStripMenuItem theme = Item("Motyw", null);
            PrepareDropDown(theme);
            AddThemeItem(theme, "Ciemny", ThemeMode.Dark);
            AddThemeItem(theme, "Jasny", ThemeMode.Light);
            AddThemeItem(theme, "Systemowy", ThemeMode.System);
            _menu.Items.Add(theme);

            _menu.Items.Add(Item("Ustawienia ekranu Windows…", delegate
            {
                try { System.Diagnostics.Process.Start("ms-settings:display"); } catch { }
            }));

            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(Item("Zamknij", delegate { ExitThread(); }));

            _menu.ResumeLayout();
        }

        private static void AddScalingItem(ToolStripMenuItem parent, string text, uint mode)
        {
            ToolStripMenuItem item = Item(text, delegate { ModeChanger.SetScaling(null, mode); });
            item.Checked = AppSettings.ScalingMode == mode;
            parent.DropDownItems.Add(item);
        }

        private static void AddThemeItem(ToolStripMenuItem parent, string text, ThemeMode mode)
        {
            ToolStripMenuItem item = Item(text, delegate { Theme.SetMode(mode); });
            item.Checked = Theme.Mode == mode;
            parent.DropDownItems.Add(item);
        }

        private void AddDisplayItems(ToolStripItemCollection items, DisplayInfo display, HashSet<string> custom)
        {
            if (display == null)
            {
                items.Add(new ToolStripLabel("Nie wykryto monitora"));
                return;
            }
            DisplayMode current = display.Current;
            bool gpu = AppSettings.GpuScaling;
            List<ResolutionOption> options = DisplayManager.Options(display, gpu);

            ToolStripLabel header = new ToolStripLabel(gpu
                ? "ROZDZIELCZOŚĆ  ·  sygnał " + display.Native.ResolutionText
                : "ROZDZIELCZOŚĆ");
            header.Font = Theme.UiFont(8.25f, FontStyle.Bold);
            header.Padding = new Padding(0, Theme.S(2), 0, Theme.S(2));
            items.Add(header);

            foreach (ResolutionOption o in options)
            {
                string label = DisplayMode.Format(o.Width, o.Height) + (custom.Contains(o.Key) ? "   · własna" : "");
                ToolStripMenuItem item = Item(label, null);
                bool isCurrent = o.Width == current.Width && o.Height == current.Height;
                item.Checked = isCurrent;
                if (isCurrent) item.Font = Theme.UiFont(9.75f, FontStyle.Bold);

                // Zachowaj bieżące odświeżanie, jeśli dostępne; w przeciwnym razie najwyższe.
                int hz = o.Rates.Contains(current.Frequency) ? current.Frequency : o.Rates.Max();
                int w = o.Width, h = o.Height;
                item.Click += delegate { ModeChanger.Change(null, display, w, h, hz); UpdateTooltip(); };
                items.Add(item);
            }

            items.Add(new ToolStripSeparator());

            ResolutionOption cur = options.FirstOrDefault(o => o.Width == current.Width && o.Height == current.Height);
            List<int> rates = cur != null ? cur.Rates : new List<int> { current.Frequency };
            ToolStripMenuItem hzMenu = Item("Odświeżanie: " + current.Frequency + " Hz", null);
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
