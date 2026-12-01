// ResolutionTray - zmiana rozdzielczości i częstotliwości odświeżania z poziomu zasobnika systemowego.
// Kompilowane kompilatorem C# z .NET Framework 4.x (składnia C# 5) - patrz build.ps1.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("ResolutionTray")]
[assembly: AssemblyProduct("ResolutionTray")]
[assembly: AssemblyDescription("Zmiana rozdzielczości i odświeżania z zasobnika systemowego")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ResolutionTray
{
    // ------------------------------------------------------------------ WinAPI

    internal static class NativeMethods
    {
        public const int ENUM_CURRENT_SETTINGS = -1;

        public const int DM_BITSPERPEL = 0x00040000;
        public const int DM_PELSWIDTH = 0x00080000;
        public const int DM_PELSHEIGHT = 0x00100000;
        public const int DM_DISPLAYFREQUENCY = 0x00400000;
        public const int DM_INTERLACED = 0x00000002;

        public const int CDS_UPDATEREGISTRY = 0x00000001;
        public const int CDS_TEST = 0x00000002;

        public const int DISP_CHANGE_SUCCESSFUL = 0;
        public const int DISP_CHANGE_RESTART = 1;

        public const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x00000001;
        public const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x00000004;
        public const int DISPLAY_DEVICE_MIRRORING_DRIVER = 0x00000008;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;

            public static DEVMODE Create()
            {
                DEVMODE dm = new DEVMODE();
                dm.dmDeviceName = new string('\0', 32);
                dm.dmFormName = new string('\0', 32);
                dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                return dm;
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;

            public static DISPLAY_DEVICE Create()
            {
                DISPLAY_DEVICE d = new DISPLAY_DEVICE();
                d.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                return d;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int ChangeDisplaySettingsEx(string deviceName, ref DEVMODE devMode, IntPtr hwnd, int flags, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool EnumDisplayDevices(string device, int devNum, ref DISPLAY_DEVICE displayDevice, int flags);
    }

    // ------------------------------------------------------------------ Model

    internal sealed class DisplayInfo
    {
        public string DeviceName;   // np. \\.\DISPLAY1
        public string MonitorName;  // np. "DELL U2720Q"
        public bool IsPrimary;
        public int Number;          // kolejny numer ekranu (1, 2, ...)
    }

    internal struct DisplayMode
    {
        public int Width;
        public int Height;
        public int Frequency;

        public DisplayMode(int w, int h, int hz) { Width = w; Height = h; Frequency = hz; }

        public bool SameResolution(DisplayMode o) { return Width == o.Width && Height == o.Height; }

        public string ResolutionText { get { return Width + " \u00D7 " + Height; } }
    }

    internal static class DisplayManager
    {
        // Ekrany podłączone do pulpitu.
        public static List<DisplayInfo> GetDisplays()
        {
            List<DisplayInfo> list = new List<DisplayInfo>();
            NativeMethods.DISPLAY_DEVICE dd = NativeMethods.DISPLAY_DEVICE.Create();
            for (int i = 0; NativeMethods.EnumDisplayDevices(null, i, ref dd, 0); i++)
            {
                bool attached = (dd.StateFlags & NativeMethods.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0;
                bool mirror = (dd.StateFlags & NativeMethods.DISPLAY_DEVICE_MIRRORING_DRIVER) != 0;
                if (attached && !mirror)
                {
                    DisplayInfo info = new DisplayInfo();
                    info.DeviceName = dd.DeviceName;
                    info.IsPrimary = (dd.StateFlags & NativeMethods.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
                    info.MonitorName = GetMonitorName(dd.DeviceName);
                    list.Add(info);
                }
                dd = NativeMethods.DISPLAY_DEVICE.Create();
            }
            // Główny ekran jako pierwszy.
            list = list.OrderByDescending(d => d.IsPrimary).ToList();
            for (int i = 0; i < list.Count; i++) list[i].Number = i + 1;
            return list;
        }

        private static string GetMonitorName(string adapterName)
        {
            NativeMethods.DISPLAY_DEVICE mon = NativeMethods.DISPLAY_DEVICE.Create();
            if (NativeMethods.EnumDisplayDevices(adapterName, 0, ref mon, 0) && !string.IsNullOrEmpty(mon.DeviceString))
                return mon.DeviceString;
            return adapterName;
        }

        public static bool TryGetCurrent(string device, out NativeMethods.DEVMODE dm)
        {
            dm = NativeMethods.DEVMODE.Create();
            return NativeMethods.EnumDisplaySettings(device, NativeMethods.ENUM_CURRENT_SETTINGS, ref dm);
        }

        public static DisplayMode GetCurrentMode(string device)
        {
            NativeMethods.DEVMODE dm;
            if (!TryGetCurrent(device, out dm)) return new DisplayMode(0, 0, 0);
            return new DisplayMode(dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency);
        }

        // Wszystkie tryby, które sterownik zgłasza dla ekranu - te same, które pokazuje
        // Ustawienia Windows (bez trybów z przeplotem, w bieżącej głębi kolorów, min. 800x600).
        public static List<DisplayMode> GetModes(string device)
        {
            NativeMethods.DEVMODE cur;
            TryGetCurrent(device, out cur);
            bool portrait = (cur.dmDisplayOrientation % 2) == 1;
            int bpp = cur.dmBitsPerPel > 0 ? cur.dmBitsPerPel : 32;

            HashSet<long> seen = new HashSet<long>(); // klucz: w|h|hz
            List<DisplayMode> modes = new List<DisplayMode>();
            NativeMethods.DEVMODE dm = NativeMethods.DEVMODE.Create();
            for (int i = 0; NativeMethods.EnumDisplaySettings(device, i, ref dm); i++)
            {
                int w = dm.dmPelsWidth, h = dm.dmPelsHeight, hz = dm.dmDisplayFrequency;
                bool interlaced = (dm.dmDisplayFlags & NativeMethods.DM_INTERLACED) != 0;
                if (dm.dmBitsPerPel == bpp && !interlaced && hz > 1)
                {
                    // Na obróconym ekranie wymiary podajemy w bieżącej orientacji.
                    if (portrait && w > h) { int t = w; w = h; h = t; }
                    if (Math.Max(w, h) >= 800 && Math.Min(w, h) >= 600)
                    {
                        long key = (long)w * 100000000L + (long)h * 10000L + hz;
                        if (seen.Add(key)) modes.Add(new DisplayMode(w, h, hz));
                    }
                }
                dm = NativeMethods.DEVMODE.Create();
            }

            // Bieżący tryb zawsze na liście (np. gdy jest poniżej progu 800x600).
            DisplayMode current = new DisplayMode(cur.dmPelsWidth, cur.dmPelsHeight, cur.dmDisplayFrequency);
            if (current.Width > 0 && !modes.Any(m => m.SameResolution(current) && m.Frequency == current.Frequency))
                modes.Add(current);

            return modes;
        }

        // Zwraca kod DISP_CHANGE_*.
        public static int Apply(string device, DisplayMode mode)
        {
            NativeMethods.DEVMODE dm;
            if (!TryGetCurrent(device, out dm)) return -1;
            dm.dmPelsWidth = mode.Width;
            dm.dmPelsHeight = mode.Height;
            dm.dmDisplayFrequency = mode.Frequency;
            dm.dmFields = NativeMethods.DM_PELSWIDTH | NativeMethods.DM_PELSHEIGHT | NativeMethods.DM_DISPLAYFREQUENCY;

            int test = NativeMethods.ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, NativeMethods.CDS_TEST, IntPtr.Zero);
            if (test != NativeMethods.DISP_CHANGE_SUCCESSFUL) return test;
            return NativeMethods.ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, NativeMethods.CDS_UPDATEREGISTRY, IntPtr.Zero);
        }

        public static string ErrorText(int code)
        {
            switch (code)
            {
                case 1: return "Wymagany jest restart komputera, aby zastosować zmianę.";
                case -1: return "Sterownik karty graficznej nie zastosował trybu.";
                case -2: return "Ten tryb nie jest obsługiwany przez ekran.";
                case -3: return "Nie udało się zapisać ustawień w rejestrze.";
                case -4: return "Nieprawidłowe flagi.";
                case -5: return "Nieprawidłowy parametr.";
                case -6: return "Karta graficzna jest zajęta (np. przez inną aplikację pełnoekranową).";
                default: return "Nieznany błąd (kod " + code + ").";
            }
        }
    }

    // ------------------------------------------------------------------ Ustawienia / autostart

    internal static class AppSettings
    {
        private const string KeyPath = @"Software\ResolutionTray";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "ResolutionTray";

        private static int ReadInt(string name, int def)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                if (k == null) return def;
                object v = k.GetValue(name);
                return v is int ? (int)v : def;
            }
        }

        private static void WriteInt(string name, int value)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
                k.SetValue(name, value, RegistryValueKind.DWord);
        }

        public static bool AskConfirmation
        {
            get { return ReadInt("AskConfirmation", 1) != 0; }
            set { WriteInt("AskConfirmation", value ? 1 : 0); }
        }

        public static bool Initialized
        {
            get { return ReadInt("Initialized", 0) != 0; }
            set { WriteInt("Initialized", value ? 1 : 0); }
        }

        private static string ExeCommand
        {
            get { return "\"" + Application.ExecutablePath + "\""; }
        }

        public static bool AutoStart
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                    return k != null && k.GetValue(RunValueName) != null;
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (value) k.SetValue(RunValueName, ExeCommand);
                    else if (k.GetValue(RunValueName) != null) k.DeleteValue(RunValueName);
                }
            }
        }

        // Przy pierwszym uruchomieniu włącza autostart; później tylko aktualizuje ścieżkę,
        // gdyby plik .exe został przeniesiony.
        public static void InitAutoStart()
        {
            if (!Initialized)
            {
                AutoStart = true;
                Initialized = true;
            }
            else if (AutoStart)
            {
                AutoStart = true;
            }
        }
    }

    // ------------------------------------------------------------------ Okno potwierdzenia

    internal sealed class ConfirmForm : Form
    {
        private const int Seconds = 15;
        private int _left = Seconds;
        private readonly Label _label;
        private readonly System.Windows.Forms.Timer _timer;

        public ConfirmForm(string modeText)
        {
            Text = "ResolutionTray";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ShowInTaskbar = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = SystemFonts.MessageBoxFont;
            Padding = new Padding(16);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.AutoSize = true;
            layout.ColumnCount = 1;
            layout.Dock = DockStyle.Fill;

            Label title = new Label();
            title.AutoSize = true;
            title.Font = new Font(Font.FontFamily, Font.Size * 1.25f, FontStyle.Bold);
            title.Text = "Zachować te ustawienia ekranu?";
            title.Margin = new Padding(0, 0, 0, 6);

            Label mode = new Label();
            mode.AutoSize = true;
            mode.Text = "Nowy tryb: " + modeText;

            _label = new Label();
            _label.AutoSize = true;
            _label.Margin = new Padding(0, 6, 0, 14);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.AutoSize = true;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.Margin = new Padding(0);

            Button revert = new Button();
            revert.Text = "Przywróć";
            revert.AutoSize = true;
            revert.MinimumSize = new Size(110, 0);
            revert.DialogResult = DialogResult.Cancel;

            Button keep = new Button();
            keep.Text = "Zachowaj zmiany";
            keep.AutoSize = true;
            keep.MinimumSize = new Size(110, 0);
            keep.DialogResult = DialogResult.OK;

            buttons.Controls.Add(revert);
            buttons.Controls.Add(keep);

            layout.Controls.Add(title);
            layout.Controls.Add(mode);
            layout.Controls.Add(_label);
            layout.Controls.Add(buttons);
            Controls.Add(layout);

            AcceptButton = keep;
            CancelButton = revert;

            UpdateLabel();
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 1000;
            _timer.Tick += delegate
            {
                _left--;
                if (_left <= 0)
                {
                    _timer.Stop();
                    DialogResult = DialogResult.Cancel;
                    Close();
                }
                else UpdateLabel();
            };
        }

        private void UpdateLabel()
        {
            _label.Text = "Poprzednie ustawienia zostaną przywrócone za " + _left + " s.";
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            _timer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }

    // ------------------------------------------------------------------ Aplikacja w zasobniku

    internal sealed class TrayApp : ApplicationContext
    {
        private readonly NotifyIcon _icon;
        private readonly ContextMenuStrip _menu;
        private bool _busy;

        public TrayApp()
        {
            _menu = new ContextMenuStrip();
            _menu.ShowCheckMargin = true;
            _menu.ShowImageMargin = false;
            _menu.Opening += delegate { BuildMenu(); };

            _icon = new NotifyIcon();
            _icon.Icon = LoadIcon();
            _icon.ContextMenuStrip = _menu;
            _icon.Visible = true;
            _icon.MouseUp += OnIconMouseUp;

            BuildMenu();
            UpdateTooltip();
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        }

        private static Icon LoadIcon()
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                {
                    if (s != null) return new Icon(s, SystemInformation.SmallIconSize);
                }
            }
            catch { }
            return SystemIcons.Application;
        }

        private void OnIconMouseUp(object sender, MouseEventArgs e)
        {
            // Lewy klik też otwiera menu.
            if (e.Button == MouseButtons.Left)
            {
                MethodInfo mi = typeof(NotifyIcon).GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic);
                if (mi != null) mi.Invoke(_icon, null);
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            UpdateTooltip();
        }

        private void UpdateTooltip()
        {
            DisplayMode m = DisplayManager.GetCurrentMode(null);
            string text = "ResolutionTray\n" + m.ResolutionText + " @ " + m.Frequency + " Hz";
            _icon.Text = text.Length > 63 ? text.Substring(0, 63) : text;
        }

        // ---------------------------------------------------------- Budowanie menu

        private void BuildMenu()
        {
            _menu.SuspendLayout();
            foreach (ToolStripItem old in _menu.Items.Cast<ToolStripItem>().ToList()) old.Dispose();
            _menu.Items.Clear();

            List<DisplayInfo> displays = DisplayManager.GetDisplays();
            if (displays.Count <= 1)
            {
                string device = displays.Count == 1 ? displays[0].DeviceName : null;
                AddDisplayItems(_menu.Items, device);
            }
            else
            {
                foreach (DisplayInfo d in displays)
                {
                    DisplayMode cur = DisplayManager.GetCurrentMode(d.DeviceName);
                    string label = "Ekran " + d.Number + (d.IsPrimary ? " (główny)" : "") + " – " + d.MonitorName
                                   + "   [" + cur.ResolutionText + " @ " + cur.Frequency + " Hz]";
                    ToolStripMenuItem sub = new ToolStripMenuItem(label);
                    ToolStripDropDownMenu dd = (ToolStripDropDownMenu)sub.DropDown;
                    dd.ShowCheckMargin = true;
                    dd.ShowImageMargin = false;
                    AddDisplayItems(sub.DropDownItems, d.DeviceName);
                    _menu.Items.Add(sub);
                }
            }

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem confirm = new ToolStripMenuItem("Pytaj o potwierdzenie zmian");
            confirm.Checked = AppSettings.AskConfirmation;
            confirm.Click += delegate { AppSettings.AskConfirmation = !AppSettings.AskConfirmation; };
            _menu.Items.Add(confirm);

            ToolStripMenuItem autostart = new ToolStripMenuItem("Uruchamiaj razem z Windows");
            autostart.Checked = AppSettings.AutoStart;
            autostart.Click += delegate
            {
                try { AppSettings.AutoStart = !AppSettings.AutoStart; }
                catch (Exception ex) { ShowError("Nie udało się zmienić autostartu: " + ex.Message); }
            };
            _menu.Items.Add(autostart);

            ToolStripMenuItem winSettings = new ToolStripMenuItem("Ustawienia ekranu Windows…");
            winSettings.Click += delegate
            {
                try { System.Diagnostics.Process.Start("ms-settings:display"); } catch { }
            };
            _menu.Items.Add(winSettings);

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exit = new ToolStripMenuItem("Zamknij");
            exit.Click += delegate { ExitThread(); };
            _menu.Items.Add(exit);

            _menu.ResumeLayout();
        }

        private void AddDisplayItems(ToolStripItemCollection items, string device)
        {
            DisplayMode current = DisplayManager.GetCurrentMode(device);
            List<DisplayMode> modes = DisplayManager.GetModes(device);

            // --- Rozdzielczości (malejąco, jak w Ustawieniach Windows)
            ToolStripLabel resHeader = new ToolStripLabel("Rozdzielczość");
            resHeader.Font = new Font(_menu.Font, FontStyle.Bold);
            resHeader.ForeColor = SystemColors.GrayText;
            items.Add(resHeader);

            var resolutions = modes
                .GroupBy(m => new { m.Width, m.Height })
                .OrderByDescending(g => g.Key.Width)
                .ThenByDescending(g => g.Key.Height);

            foreach (var g in resolutions)
            {
                List<DisplayMode> rates = g.ToList();
                DisplayMode first = rates[0];
                ToolStripMenuItem item = new ToolStripMenuItem(first.ResolutionText);
                bool isCurrent = first.SameResolution(current);
                item.Checked = isCurrent;
                if (isCurrent) item.Font = new Font(_menu.Font, FontStyle.Bold);

                // Zachowaj bieżące odświeżanie, jeśli dostępne; w przeciwnym razie najwyższe.
                DisplayMode target = rates.Any(r => r.Frequency == current.Frequency)
                    ? rates.First(r => r.Frequency == current.Frequency)
                    : rates.OrderByDescending(r => r.Frequency).First();

                string dev = device;
                item.Click += delegate { ChangeMode(dev, target); };
                items.Add(item);
            }

            items.Add(new ToolStripSeparator());

            // --- Częstotliwość odświeżania dla bieżącej rozdzielczości
            ToolStripMenuItem hzMenu = new ToolStripMenuItem("Częstotliwość odświeżania: " + current.Frequency + " Hz");
            ToolStripDropDownMenu hzDrop = (ToolStripDropDownMenu)hzMenu.DropDown;
            hzDrop.ShowCheckMargin = true;
            hzDrop.ShowImageMargin = false;

            foreach (DisplayMode m in modes.Where(x => x.SameResolution(current)).OrderByDescending(x => x.Frequency))
            {
                ToolStripMenuItem hz = new ToolStripMenuItem(m.Frequency + " Hz");
                hz.Checked = m.Frequency == current.Frequency;
                if (hz.Checked) hz.Font = new Font(_menu.Font, FontStyle.Bold);
                DisplayMode target = m;
                string dev = device;
                hz.Click += delegate { ChangeMode(dev, target); };
                hzDrop.Items.Add(hz);
            }
            items.Add(hzMenu);
        }

        // ---------------------------------------------------------- Zmiana trybu

        private void ChangeMode(string device, DisplayMode target)
        {
            if (_busy) return;
            DisplayMode previous = DisplayManager.GetCurrentMode(device);
            if (previous.SameResolution(target) && previous.Frequency == target.Frequency) return;

            _busy = true;
            try
            {
                int result = DisplayManager.Apply(device, target);
                if (result == NativeMethods.DISP_CHANGE_RESTART)
                {
                    ShowInfo(DisplayManager.ErrorText(result));
                    return;
                }
                if (result != NativeMethods.DISP_CHANGE_SUCCESSFUL)
                {
                    ShowError("Nie udało się ustawić " + target.ResolutionText + " @ " + target.Frequency + " Hz.\n"
                              + DisplayManager.ErrorText(result));
                    return;
                }

                if (AppSettings.AskConfirmation)
                {
                    DialogResult answer;
                    using (ConfirmForm f = new ConfirmForm(target.ResolutionText + " @ " + target.Frequency + " Hz"))
                        answer = f.ShowDialog();

                    if (answer != DialogResult.OK)
                    {
                        int back = DisplayManager.Apply(device, previous);
                        if (back != NativeMethods.DISP_CHANGE_SUCCESSFUL)
                            ShowError("Nie udało się przywrócić poprzedniego trybu.\n" + DisplayManager.ErrorText(back));
                    }
                }
            }
            finally
            {
                _busy = false;
                UpdateTooltip();
            }
        }

        private static void ShowError(string msg)
        {
            MessageBox.Show(msg, "ResolutionTray", MessageBoxButtons.OK, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
        }

        private static void ShowInfo(string msg)
        {
            MessageBox.Show(msg, "ResolutionTray", MessageBoxButtons.OK, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
        }

        protected override void ExitThreadCore()
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            _icon.Visible = false;
            _icon.Dispose();
            _menu.Dispose();
            base.ExitThreadCore();
        }
    }

    // ------------------------------------------------------------------ Start

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\ResolutionTray_SingleInstance", out createdNew))
            {
                if (!createdNew) return; // już działa

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                try { AppSettings.InitAutoStart(); } catch { }

                Application.Run(new TrayApp());
            }
        }
    }
}
