using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ResolutionTray
{
    internal struct DisplayMode
    {
        public int Width;
        public int Height;
        public int Frequency;

        public DisplayMode(int w, int h, int hz) { Width = w; Height = h; Frequency = hz; }

        public bool SameResolution(DisplayMode o) { return Width == o.Width && Height == o.Height; }
        public bool SameAs(DisplayMode o) { return SameResolution(o) && Frequency == o.Frequency; }

        public string ResolutionText { get { return Format(Width, Height); } }
        public string FullText { get { return ResolutionText + " @ " + Frequency + " Hz"; } }
        public string Key { get { return Width + "x" + Height; } }

        public static string Format(int w, int h) { return w + " \u00D7 " + h; }

        // Proporcje obrazu, np. "16:9", "32:9"; dla nietypowych - najbliższe znane z "≈".
        public static string Aspect(int w, int h)
        {
            if (w <= 0 || h <= 0) return "";
            double r = (double)w / h;
            string[] names = { "4:3", "5:4", "3:2", "16:10", "16:9", "21:9", "32:10", "32:9" };
            double[] values = { 4.0 / 3, 5.0 / 4, 3.0 / 2, 16.0 / 10, 16.0 / 9, 64.0 / 27, 32.0 / 10, 32.0 / 9 };
            int g = Gcd(w, h);
            for (int i = 0; i < values.Length; i++)
            {
                if (Math.Abs(r - values[i]) / values[i] < 0.004) return names[i];
            }
            if (w / g <= 32 && h / g <= 32) return (w / g) + ":" + (h / g);
            for (int i = 0; i < values.Length; i++)
            {
                if (Math.Abs(r - values[i]) / values[i] < 0.02) return "\u2248" + names[i];
            }
            if (w > h * 2.2) return "\u2248" + Math.Round(r * 9) + ":9";
            return r.ToString("0.00", CultureInfo.CurrentCulture) + ":1";
        }

        private static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return a; }
    }

    internal sealed class DisplayInfo
    {
        public string DeviceName;      // \\.\DISPLAY1
        public string AdapterName;     // NVIDIA GeForce RTX 4070
        public string MonitorName;     // np. "Odyssey G9" (z EDID) albo nazwa ogólna
        public string Connection;      // DisplayPort, HDMI...
        public bool IsPrimary;
        public int Number;
        public Rectangle Bounds;
        public int ScalePercent;
        public double ExactRefresh;    // np. 239,76 (sygnał do monitora)
        public int SignalWidth;        // rozdzielczość sygnału wysyłanego do monitora
        public int SignalHeight;
        public uint Scaling;           // DISPLAYCONFIG_SCALING_*
        public string MonitorDevicePath; // \\?\DISPLAY#SAM7179#...  (do odczytu EDID)
        public int Orientation;        // 0..3

        // Pulpit ma inną rozdzielczość niż sygnał - obraz skaluje karta graficzna.
        public bool IsGpuScaled
        {
            get { return SignalWidth > 0 && (SignalWidth != Current.Width || SignalHeight != Current.Height); }
        }

        public string ScalingText
        {
            get
            {
                return IsGpuScaled ? L.T("Karta graficzna (GPU)", "Graphics card (GPU)") : L.T("Brak (obraz 1:1)", "None (1:1 image)");
            }
        }
        public int BitsPerPixel;
        public DisplayMode Current;
        public DisplayMode Native;     // największa rozdzielczość z najwyższym odświeżaniem
        public List<DisplayMode> Modes = new List<DisplayMode>();

        public string OrientationText
        {
            get
            {
                switch (Orientation)
                {
                    case 1: return L.T("Pionowa", "Portrait");
                    case 2: return L.T("Pozioma (odwrócona)", "Landscape (flipped)");
                    case 3: return L.T("Pionowa (odwrócona)", "Portrait (flipped)");
                    default: return L.T("Pozioma", "Landscape");
                }
            }
        }

        public int MaxFrequency { get { return Modes.Count == 0 ? Current.Frequency : Modes.Max(m => m.Frequency); } }

        public int ResolutionCount { get { return Modes.Select(m => m.Key).Distinct().Count(); } }
    }

    internal static class DisplayManager
    {
        private sealed class TargetInfo
        {
            public string Name;
            public uint Technology;
            public double Refresh;
            public int SignalWidth, SignalHeight;
            public uint Scaling;
            public string DevicePath;
        }

        public static List<DisplayInfo> GetDisplays()
        {
            Dictionary<string, TargetInfo> targets = QueryTargets();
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
                    info.AdapterName = dd.DeviceString;
                    info.IsPrimary = (dd.StateFlags & NativeMethods.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;

                    TargetInfo t;
                    if (targets.TryGetValue(dd.DeviceName, out t))
                    {
                        info.MonitorName = string.IsNullOrEmpty(t.Name) ? null : t.Name;
                        info.Connection = TechnologyText(t.Technology);
                        info.ExactRefresh = t.Refresh;
                        info.SignalWidth = t.SignalWidth;
                        info.SignalHeight = t.SignalHeight;
                        info.Scaling = t.Scaling;
                        info.MonitorDevicePath = t.DevicePath;
                    }
                    if (info.MonitorName == null) info.MonitorName = GetMonitorDeviceString(dd.DeviceName);
                    if (info.Connection == null) info.Connection = L.T("Nieznane", "Unknown");

                    FillModeInfo(info);
                    FillScreenInfo(info);
                    // Częstotliwość bieżącego trybu = faktyczne odświeżanie sygnału (ważne przy skalowaniu GPU).
                    if (info.ExactRefresh > 0) info.Current.Frequency = (int)Math.Round(info.ExactRefresh);
                    list.Add(info);
                }
                dd = NativeMethods.DISPLAY_DEVICE.Create();
            }

            list = list.OrderByDescending(d => d.IsPrimary).ThenBy(d => d.Bounds.X).ToList();
            for (int i = 0; i < list.Count; i++) list[i].Number = i + 1;
            return list;
        }

        private static string GetMonitorDeviceString(string adapterName)
        {
            NativeMethods.DISPLAY_DEVICE mon = NativeMethods.DISPLAY_DEVICE.Create();
            if (NativeMethods.EnumDisplayDevices(adapterName, 0, ref mon, 0) && !string.IsNullOrEmpty(mon.DeviceString))
                return mon.DeviceString;
            return "Monitor";
        }

        private static void FillModeInfo(DisplayInfo info)
        {
            NativeMethods.DEVMODE cur;
            if (TryGetCurrent(info.DeviceName, out cur))
            {
                info.Current = new DisplayMode(cur.dmPelsWidth, cur.dmPelsHeight, cur.dmDisplayFrequency);
                info.Orientation = cur.dmDisplayOrientation;
                info.BitsPerPixel = cur.dmBitsPerPel;
            }
            info.Modes = GetModes(info.DeviceName);
            if (info.Modes.Count > 0)
            {
                DisplayMode biggest = info.Modes.OrderByDescending(m => (long)m.Width * m.Height).ThenByDescending(m => m.Frequency).First();
                info.Native = biggest;
            }
            else info.Native = info.Current;
        }

        private static void FillScreenInfo(DisplayInfo info)
        {
            info.ScalePercent = 100;
            foreach (Screen s in Screen.AllScreens)
            {
                if (string.Equals(s.DeviceName, info.DeviceName, StringComparison.OrdinalIgnoreCase))
                {
                    info.Bounds = s.Bounds;
                    try
                    {
                        NativeMethods.POINT pt = new NativeMethods.POINT();
                        pt.X = s.Bounds.X + s.Bounds.Width / 2;
                        pt.Y = s.Bounds.Y + s.Bounds.Height / 2;
                        IntPtr hmon = NativeMethods.MonitorFromPoint(pt, NativeMethods.MONITOR_DEFAULTTONEAREST);
                        uint dx, dy;
                        if (NativeMethods.GetDpiForMonitor(hmon, 0, out dx, out dy) == 0 && dx > 0)
                            info.ScalePercent = (int)Math.Round(dx * 100.0 / 96.0);
                    }
                    catch { }
                    break;
                }
            }
        }

        private static Dictionary<string, TargetInfo> QueryTargets()
        {
            Dictionary<string, TargetInfo> map = new Dictionary<string, TargetInfo>(StringComparer.OrdinalIgnoreCase);
            try
            {
                uint np, nm;
                if (NativeMethods.GetDisplayConfigBufferSizes(NativeMethods.QDC_ONLY_ACTIVE_PATHS, out np, out nm) != 0) return map;
                NativeMethods.DISPLAYCONFIG_PATH_INFO[] paths = new NativeMethods.DISPLAYCONFIG_PATH_INFO[np];
                NativeMethods.DISPLAYCONFIG_MODE_INFO[] modes = new NativeMethods.DISPLAYCONFIG_MODE_INFO[nm];
                if (NativeMethods.QueryDisplayConfig(NativeMethods.QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) return map;

                for (int i = 0; i < np; i++)
                {
                    NativeMethods.DISPLAYCONFIG_PATH_INFO p = paths[i];

                    NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME src = new NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                    src.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                    src.header.size = (uint)Marshal.SizeOf(typeof(NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                    src.header.adapterId = p.sourceInfo.adapterId;
                    src.header.id = p.sourceInfo.id;
                    if (NativeMethods.DisplayConfigGetDeviceInfo(ref src) != 0) continue;

                    TargetInfo info = new TargetInfo();
                    info.Technology = p.targetInfo.outputTechnology;
                    info.Scaling = p.targetInfo.scaling;
                    if (p.targetInfo.refreshRate.Denominator != 0)
                        info.Refresh = (double)p.targetInfo.refreshRate.Numerator / p.targetInfo.refreshRate.Denominator;
                    uint ti = p.targetInfo.modeInfoIdx;
                    if (ti < nm && modes[ti].infoType == NativeMethods.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
                    {
                        info.SignalWidth = (int)modes[ti].activeWidth;
                        info.SignalHeight = (int)modes[ti].activeHeight;
                        if (modes[ti].VSync > 0) info.Refresh = modes[ti].VSync;
                    }

                    NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME tgt = new NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME();
                    tgt.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
                    tgt.header.size = (uint)Marshal.SizeOf(typeof(NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME));
                    tgt.header.adapterId = p.targetInfo.adapterId;
                    tgt.header.id = p.targetInfo.id;
                    if (NativeMethods.DisplayConfigGetDeviceInfo(ref tgt) == 0)
                    {
                        info.Name = tgt.monitorFriendlyDeviceName;
                        info.DevicePath = tgt.monitorDevicePath;
                        info.Technology = tgt.outputTechnology;
                    }

                    if (!map.ContainsKey(src.viewGdiDeviceName)) map[src.viewGdiDeviceName] = info;
                }
            }
            catch { }
            return map;
        }

        private static string TechnologyText(uint t)
        {
            switch (t)
            {
                case 0: return "VGA";
                case 1: return "S-Video";
                case 2: return "Composite";
                case 3: return "Component";
                case 4: return "DVI";
                case 5: return "HDMI";
                case 6: return "LVDS";
                case 9: return "SDI";
                case 10: return "DisplayPort";
                case 11: return L.T("DisplayPort (wbudowany)", "DisplayPort (embedded)");
                case 12: return "UDI";
                case 13: return L.T("UDI (wbudowany)", "UDI (embedded)");
                case 15: return "Miracast";
                case 16: return L.T("Pośrednie (przewodowe)", "Indirect (wired)");
                case 17: return L.T("Pośrednie (wirtualne)", "Indirect (virtual)");
                case 0x80000000: return L.T("Wbudowany ekran", "Built-in display");
                default: return L.T("Inne", "Other");
            }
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

        // Tryby, które sterownik zgłasza dla ekranu - te same co w Ustawieniach Windows
        // (bez trybów z przeplotem, w bieżącej głębi kolorów, min. 800x600).
        public static List<DisplayMode> GetModes(string device)
        {
            NativeMethods.DEVMODE cur;
            TryGetCurrent(device, out cur);
            bool portrait = (cur.dmDisplayOrientation % 2) == 1;
            int bpp = cur.dmBitsPerPel > 0 ? cur.dmBitsPerPel : 32;

            HashSet<long> seen = new HashSet<long>();
            List<DisplayMode> modes = new List<DisplayMode>();
            NativeMethods.DEVMODE dm = NativeMethods.DEVMODE.Create();
            for (int i = 0; NativeMethods.EnumDisplaySettings(device, i, ref dm); i++)
            {
                int w = dm.dmPelsWidth, h = dm.dmPelsHeight, hz = dm.dmDisplayFrequency;
                bool interlaced = (dm.dmDisplayFlags & NativeMethods.DM_INTERLACED) != 0;
                if (dm.dmBitsPerPel == bpp && !interlaced && hz > 1)
                {
                    if (portrait && w > h) { int t = w; w = h; h = t; }
                    if (Math.Max(w, h) >= 800 && Math.Min(w, h) >= 600)
                    {
                        long key = (long)w * 100000000L + (long)h * 10000L + hz;
                        if (seen.Add(key)) modes.Add(new DisplayMode(w, h, hz));
                    }
                }
                dm = NativeMethods.DEVMODE.Create();
            }

            DisplayMode current = new DisplayMode(cur.dmPelsWidth, cur.dmPelsHeight, cur.dmDisplayFrequency);
            if (current.Width > 0 && !modes.Any(m => m.SameAs(current)))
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

        // ---------------------------------------------------------- Skalowanie GPU (natywny sygnał)

        public const int ERROR_DISPLAY_CONFIG = 9000;

        // Pulpit w rozdzielczości w x h, a do monitora zawsze natywny sygnał (native) z odświeżaniem hz.
        // Karta graficzna skaluje obraz zgodnie z "scaling" (DISPLAYCONFIG_SCALING_*).
        // Zwraca 0 albo kod błędu (DISP_CHANGE_* lub Win32 z SetDisplayConfig).
        public static int ApplyScaled(string device, DisplayMode native, int w, int h, int hz, uint scaling, bool validateOnly)
        {
            // Natywna rozdzielczość: zwykła zmiana trybu (ustawia też pulpit z powrotem na natywny).
            if (w == native.Width && h == native.Height)
                return validateOnly ? 0 : Apply(device, new DisplayMode(w, h, hz));

            DisplayConfigSnapshot snap = DisplayConfigSnapshot.Capture();
            if (snap == null) return ERROR_DISPLAY_CONFIG;
            int pi = snap.FindPath(device);
            if (pi < 0) return ERROR_DISPLAY_CONFIG;

            // 1. Sygnał do monitora musi być natywny i mieć wybrane odświeżanie.
            if (!snap.IsSignal(pi, native.Width, native.Height, hz))
            {
                if (validateOnly) return 0;
                int r = Apply(device, new DisplayMode(native.Width, native.Height, hz));
                if (r != NativeMethods.DISP_CHANGE_SUCCESSFUL) return r;
                snap = DisplayConfigSnapshot.Capture();
                if (snap == null) return ERROR_DISPLAY_CONFIG;
                pi = snap.FindPath(device);
                if (pi < 0) return ERROR_DISPLAY_CONFIG;
            }
            // 2. Zmiana tylko rozdzielczości pulpitu (źródła); sygnał zostaje bez zmian.
            uint si = snap.Paths[pi].sourceInfo.modeInfoIdx;
            if (si >= snap.Modes.Length || snap.Modes[si].infoType != NativeMethods.DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)
                return ERROR_DISPLAY_CONFIG;
            snap.Modes[si].sourceWidth = (uint)w;
            snap.Modes[si].sourceHeight = (uint)h;
            snap.Paths[pi].targetInfo.scaling = scaling;

            int v = snap.Set(NativeMethods.SDC_USE_SUPPLIED_DISPLAY_CONFIG | NativeMethods.SDC_VALIDATE);
            if (v != 0 || validateOnly) return v;
            return snap.Set(NativeMethods.SDC_USE_SUPPLIED_DISPLAY_CONFIG | NativeMethods.SDC_APPLY |
                            NativeMethods.SDC_SAVE_TO_DATABASE | NativeMethods.SDC_ALLOW_CHANGES);
        }

        // Rozdzielczości do wyboru z dostępnymi częstotliwościami.
        // Ze skalowaniem GPU każda rozdzielczość (do natywnej) ma odświeżanie natywnego trybu.
        public static List<ResolutionOption> Options(DisplayInfo d, bool gpuScaling)
        {
            List<int> nativeRates = d.Modes.Where(m => m.SameResolution(d.Native))
                .Select(m => m.Frequency).Distinct().OrderByDescending(x => x).ToList();
            List<ResolutionOption> list = new List<ResolutionOption>();
            foreach (var g in d.Modes.GroupBy(m => m.Key))
            {
                DisplayMode first = g.First();
                if (gpuScaling && (first.Width > d.Native.Width || first.Height > d.Native.Height)) continue;
                ResolutionOption o = new ResolutionOption();
                o.Width = first.Width;
                o.Height = first.Height;
                o.Rates = gpuScaling && nativeRates.Count > 0
                    ? nativeRates
                    : g.Select(m => m.Frequency).Distinct().OrderByDescending(x => x).ToList();
                list.Add(o);
            }
            return list.OrderByDescending(o => o.Width).ThenByDescending(o => o.Height).ToList();
        }

        public static string ErrorText(int code)
        {
            switch (code)
            {
                case ERROR_DISPLAY_CONFIG: return L.T("Nie udało się odczytać konfiguracji ekranów (DisplayConfig).", "Could not read the display configuration (DisplayConfig).");
                case 5: return L.T("Brak dostępu do zmiany konfiguracji ekranu (np. ekran blokady lub sesja zdalna).", "No access to change the display configuration (e.g. lock screen or remote session).");
                case 31: return L.T("Sterownik karty graficznej odrzucił tę konfigurację.", "The graphics driver rejected this configuration.");
                case 50: return L.T("Sterownik nie obsługuje tej rozdzielczości przy natywnym sygnale.", "The driver does not support this resolution with the native signal.");
                case 87: return L.T("Sterownik nie przyjął tej rozdzielczości przy natywnym sygnale. Dodaj ją w sekcji „Własne rozdzielczości”.", "The driver did not accept this resolution with the native signal. Add it in the Custom resolutions section.");
                case 1610: return L.T("Nieprawidłowa konfiguracja ekranów.", "Invalid display configuration.");
                case 1: return L.T("Wymagany jest restart komputera, aby zastosować zmianę.", "A restart is required to apply this change.");
                case -1: return L.T("Sterownik karty graficznej nie zastosował trybu.", "The graphics driver did not apply the mode.");
                case -2: return L.T("Ten tryb nie jest obsługiwany przez ekran.", "This mode is not supported by the display.");
                case -3: return L.T("Nie udało się zapisać ustawień w rejestrze.", "Could not save the settings to the registry.");
                case -4: return L.T("Nieprawidłowe flagi.", "Invalid flags.");
                case -5: return L.T("Nieprawidłowy parametr.", "Invalid parameter.");
                case -6: return L.T("Karta graficzna jest zajęta (np. przez grę pełnoekranową).", "The graphics card is busy (e.g. a full-screen game).");
                default: return L.T("Nieznany błąd (kod ", "Unknown error (code ") + code + ").";
            }
        }
    }
}

namespace ResolutionTray
{
    internal sealed class ResolutionOption
    {
        public int Width, Height;
        public List<int> Rates = new List<int>();
        public string Key { get { return Width + "x" + Height; } }
    }

    // Pełna konfiguracja ekranów (QueryDisplayConfig) - do zmiany i do dokładnego przywrócenia.
    internal sealed class DisplayConfigSnapshot
    {
        public NativeMethods.DISPLAYCONFIG_PATH_INFO[] Paths;
        public NativeMethods.DISPLAYCONFIG_MODE_INFO[] Modes;

        public static DisplayConfigSnapshot Capture()
        {
            try
            {
                uint np, nm;
                if (NativeMethods.GetDisplayConfigBufferSizes(NativeMethods.QDC_ONLY_ACTIVE_PATHS, out np, out nm) != 0) return null;
                NativeMethods.DISPLAYCONFIG_PATH_INFO[] paths = new NativeMethods.DISPLAYCONFIG_PATH_INFO[np];
                NativeMethods.DISPLAYCONFIG_MODE_INFO[] modes = new NativeMethods.DISPLAYCONFIG_MODE_INFO[nm];
                if (NativeMethods.QueryDisplayConfig(NativeMethods.QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) return null;
                if (paths.Length != np) Array.Resize(ref paths, (int)np);
                if (modes.Length != nm) Array.Resize(ref modes, (int)nm);
                DisplayConfigSnapshot s = new DisplayConfigSnapshot();
                s.Paths = paths;
                s.Modes = modes;
                return s;
            }
            catch { return null; }
        }

        public int FindPath(string gdiDeviceName)
        {
            for (int i = 0; i < Paths.Length; i++)
            {
                NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME src = new NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                src.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                src.header.size = (uint)Marshal.SizeOf(typeof(NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME));
                src.header.adapterId = Paths[i].sourceInfo.adapterId;
                src.header.id = Paths[i].sourceInfo.id;
                if (NativeMethods.DisplayConfigGetDeviceInfo(ref src) == 0 &&
                    string.Equals(src.viewGdiDeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        // Czy ścieżka wysyła do monitora sygnał w x h z odświeżaniem hz (po zaokrągleniu).
        public bool IsSignal(int pathIndex, int w, int h, int hz)
        {
            uint ti = Paths[pathIndex].targetInfo.modeInfoIdx;
            if (ti >= Modes.Length || Modes[ti].infoType != NativeMethods.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET) return false;
            NativeMethods.DISPLAYCONFIG_MODE_INFO t = Modes[ti];
            return t.activeWidth == w && t.activeHeight == h && (int)Math.Round(t.VSync) == hz;
        }

        public int Set(uint flags)
        {
            return NativeMethods.SetDisplayConfig((uint)Paths.Length, Paths, (uint)Modes.Length, Modes, flags);
        }

        public int Restore()
        {
            return Set(NativeMethods.SDC_USE_SUPPLIED_DISPLAY_CONFIG | NativeMethods.SDC_APPLY |
                       NativeMethods.SDC_SAVE_TO_DATABASE | NativeMethods.SDC_ALLOW_CHANGES);
        }
    }
}
