using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ResolutionTray
{
    // Ustawienia aplikacji w HKCU\Software\ResolutionTray oraz autostart.
    internal static class AppSettings
    {
        private const string KeyPath = @"Software\ResolutionTray";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "ResolutionTray";

        private static object Read(string name)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
                return k == null ? null : k.GetValue(name);
        }

        private static int ReadInt(string name, int def)
        {
            object v = Read(name);
            return v is int ? (int)v : def;
        }

        private static string ReadString(string name)
        {
            return Read(name) as string ?? "";
        }

        private static void Write(string name, object value, RegistryValueKind kind)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyPath))
                k.SetValue(name, value, kind);
        }

        public static bool AskConfirmation
        {
            get { return ReadInt("AskConfirmation", 1) != 0; }
            set { Write("AskConfirmation", value ? 1 : 0, RegistryValueKind.DWord); }
        }

        public static bool Initialized
        {
            get { return ReadInt("Initialized", 0) != 0; }
            set { Write("Initialized", value ? 1 : 0, RegistryValueKind.DWord); }
        }

        // Zawsze wysyłaj do monitora natywny sygnał, a rozdzielczość pulpitu skaluj na GPU.
        public static bool GpuScaling
        {
            get { return ReadInt("GpuScaling", 1) != 0; }
            set { Write("GpuScaling", value ? 1 : 0, RegistryValueKind.DWord); }
        }

        // DISPLAYCONFIG_SCALING_*: 4 = z zachowaniem proporcji, 3 = rozciągnięty, 2 = wyśrodkowany.
        public static uint ScalingMode
        {
            get
            {
                int v = ReadInt("ScalingMode", 4);
                return v == 2 || v == 3 || v == 4 ? (uint)v : 4u;
            }
            set { Write("ScalingMode", (int)value, RegistryValueKind.DWord); }
        }

        public static Language Language
        {
            get
            {
                int v = ReadInt("Language", (int)ResolutionTray.Language.System);
                return v >= 0 && v <= 2 ? (Language)v : ResolutionTray.Language.System;
            }
            set { Write("Language", (int)value, RegistryValueKind.DWord); }
        }

        // Ulubione rozdzielczości ("3440x1440").
        public static List<string> Favorites
        {
            get { return ParseList(ReadString("Favorites")); }
            set { Write("Favorites", string.Join(";", value), RegistryValueKind.String); }
        }

        public static bool ToggleFavorite(string key)
        {
            List<string> f = Favorites;
            bool added;
            if (f.Contains(key)) { f.Remove(key); added = false; }
            else { f.Add(key); added = true; }
            Favorites = f;
            return added;
        }

        // Skróty klawiszowe przypisane do rozdzielczości.
        public static List<HotkeyBinding> Hotkeys
        {
            get
            {
                return ReadString("Hotkeys").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(HotkeyBinding.Parse).Where(b => b != null).ToList();
            }
            set { Write("Hotkeys", string.Join(";", value.Select(b => b.Serialize())), RegistryValueKind.String); }
        }

        // Skrót otwierający nakładkę z ulubionymi: "mods|vk" (domyślnie Ctrl + Alt + Spacja, "0|0" = wyłączony).
        public static void GetOverlayHotkey(out int mods, out int vk)
        {
            mods = HotkeyBinding.MOD_CONTROL | HotkeyBinding.MOD_ALT;
            vk = 0x20;
            string[] p = ReadString("OverlayHotkey").Split('|');
            int m, v;
            if (p.Length == 2 && int.TryParse(p[0], out m) && int.TryParse(p[1], out v)) { mods = m; vk = v; }
        }

        public static void SetOverlayHotkey(int mods, int vk)
        {
            Write("OverlayHotkey", mods + "|" + vk, RegistryValueKind.String);
        }

        public static string OverlayHotkeyText
        {
            get
            {
                int m, v;
                GetOverlayHotkey(out m, out v);
                return v == 0 ? "" : string.Join(" + ", HotkeyBinding.KeyNames(m, v));
            }
        }

        // Wszystkie wartości ustawień (do eksportu konfiguracji).
        public static Dictionary<string, object> ReadAll()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyPath))
            {
                if (k == null) return d;
                foreach (string name in k.GetValueNames()) d[name] = k.GetValue(name);
            }
            return d;
        }

        public static void WriteRaw(string name, object value)
        {
            if (value is int) Write(name, value, RegistryValueKind.DWord);
            else if (value is string) Write(name, value, RegistryValueKind.String);
        }

        // Gdy są ulubione, menu w trayu pokazuje tylko je (i natywną rozdzielczość).
        public static bool TrayFavoritesOnly
        {
            get { return ReadInt("TrayFavoritesOnly", 1) != 0; }
            set { Write("TrayFavoritesOnly", value ? 1 : 0, RegistryValueKind.DWord); }
        }

        // Czas na potwierdzenie zmiany trybu (s).
        public static int ConfirmSeconds
        {
            get
            {
                int v = ReadInt("ConfirmSeconds", 15);
                return v >= 5 && v <= 60 ? v : 15;
            }
            set { Write("ConfirmSeconds", value, RegistryValueKind.DWord); }
        }

        public static ThemeMode Theme
        {
            get
            {
                int v = ReadInt("Theme", (int)ThemeMode.Dark);
                return v >= 0 && v <= 2 ? (ThemeMode)v : ThemeMode.Dark;
            }
            set { Write("Theme", (int)value, RegistryValueKind.DWord); }
        }

        // Własne rozdzielczości wybrane przez użytkownika ("3840x1440").
        public static List<string> CustomResolutions
        {
            get { return ParseList(ReadString("CustomResolutions")); }
            set { Write("CustomResolutions", string.Join(";", value), RegistryValueKind.String); }
        }

        // Rozdzielczości, które ta aplikacja faktycznie dopisała do NV_Modes
        // (tylko te może później usunąć - nigdy domyślnych trybów sterownika).
        public static List<string> NvAddedModes
        {
            get { return ParseList(ReadString("NvAddedModes")); }
            set { Write("NvAddedModes", string.Join(";", value), RegistryValueKind.String); }
        }

        public static List<string> ParseList(string s)
        {
            return s.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim().ToLowerInvariant())
                    .Where(IsResKey)
                    .Distinct()
                    .ToList();
        }

        public static bool IsResKey(string s)
        {
            int w, h;
            return TryParseRes(s, out w, out h);
        }

        public static bool TryParseRes(string s, out int w, out int h)
        {
            w = h = 0;
            string[] p = s.Split('x');
            return p.Length == 2 && int.TryParse(p[0], out w) && int.TryParse(p[1], out h) && w > 0 && h > 0;
        }

        // ---------------------------------------------------------- Autostart

        private static string RunCommand
        {
            get { return "\"" + Application.ExecutablePath + "\" --tray"; }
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
                    if (value) k.SetValue(RunValueName, RunCommand);
                    else if (k.GetValue(RunValueName) != null) k.DeleteValue(RunValueName);
                }
            }
        }

        // Przy pierwszym uruchomieniu włącza autostart; później odświeża ścieżkę
        // (gdyby .exe został przeniesiony).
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
}
