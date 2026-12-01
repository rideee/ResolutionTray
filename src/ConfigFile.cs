using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace ResolutionTray
{
    // Eksport i import całej konfiguracji do pliku JSON.
    internal static class ConfigFile
    {
        private const string Format = "ResolutionTray.Config";

        // Ustawienia, które przenosimy między komputerami. Pomijamy stan tej maszyny
        // (Initialized, NvAddedModes - lista wpisów faktycznie dopisanych do sterownika).
        private static readonly string[] IntKeys = { "AskConfirmation", "ConfirmSeconds", "GpuScaling", "ScalingMode", "Theme", "Language", "TrayFavoritesOnly" };
        private static readonly string[] StringKeys = { "CustomResolutions", "Favorites", "Hotkeys", "OverlayHotkey" };

        public static void Export(string path)
        {
            // Wartości efektywne (także domyślne), żeby import odtworzył dokładnie ten sam stan.
            Dictionary<string, object> settings = new Dictionary<string, object>();
            settings["AskConfirmation"] = AppSettings.AskConfirmation ? 1 : 0;
            settings["ConfirmSeconds"] = AppSettings.ConfirmSeconds;
            settings["GpuScaling"] = AppSettings.GpuScaling ? 1 : 0;
            settings["ScalingMode"] = (int)AppSettings.ScalingMode;
            settings["Theme"] = (int)AppSettings.Theme;
            settings["Language"] = (int)AppSettings.Language;
            settings["TrayFavoritesOnly"] = AppSettings.TrayFavoritesOnly ? 1 : 0;
            settings["CustomResolutions"] = string.Join(";", AppSettings.CustomResolutions);
            settings["Favorites"] = string.Join(";", AppSettings.Favorites);
            settings["Hotkeys"] = string.Join(";", AppSettings.Hotkeys.Select(b => b.Serialize()));
            int om, ov;
            AppSettings.GetOverlayHotkey(out om, out ov);
            settings["OverlayHotkey"] = om + "|" + ov;

            Dictionary<string, object> root = new Dictionary<string, object>();
            root["format"] = Format;
            root["formatVersion"] = 1;
            root["app"] = AppInfo.Name;
            root["appVersion"] = MainForm.Version;
            root["exported"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            root["autoStart"] = AppSettings.AutoStart;
            root["settings"] = settings;

            string json = new JavaScriptSerializer().Serialize(root);
            File.WriteAllText(path, Indent(json), new UTF8Encoding(false));
        }

        // Zwraca liczbę zaimportowanych ustawień albo rzuca wyjątek z opisem problemu.
        public static int Import(string path)
        {
            Dictionary<string, object> root;
            try
            {
                root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(path, Encoding.UTF8));
            }
            catch
            {
                throw new InvalidDataException(L.T("To nie jest prawidłowy plik JSON.", "This is not a valid JSON file."));
            }
            if (root == null || !Format.Equals(root.ContainsKey("format") ? root["format"] as string : null))
                throw new InvalidDataException(L.T("To nie jest plik konfiguracji tej aplikacji.", "This is not a configuration file of this app."));

            Dictionary<string, object> settings = root.ContainsKey("settings") ? root["settings"] as Dictionary<string, object> : null;
            if (settings == null) throw new InvalidDataException(L.T("Plik nie zawiera ustawień.", "The file contains no settings."));

            int count = 0;
            foreach (string k in IntKeys)
            {
                object v;
                if (settings.TryGetValue(k, out v) && v is int) { AppSettings.WriteRaw(k, (int)v); count++; }
            }
            foreach (string k in StringKeys)
            {
                object v;
                if (settings.TryGetValue(k, out v) && v is string) { AppSettings.WriteRaw(k, Sanitize(k, (string)v)); count++; }
            }
            object auto;
            if (root.TryGetValue("autoStart", out auto) && auto is bool) { AppSettings.AutoStart = (bool)auto; count++; }
            return count;
        }

        // Odrzuca niepoprawne wpisy (np. ręcznie edytowany plik).
        private static string Sanitize(string key, string value)
        {
            if (key == "OverlayHotkey")
            {
                string[] p = value.Split('|');
                int m, v;
                return p.Length == 2 && int.TryParse(p[0], out m) && int.TryParse(p[1], out v) ? m + "|" + v : "";
            }
            if (key == "Hotkeys")
                return string.Join(";", value.Split(';').Select(HotkeyBinding.Parse).Where(b => b != null).Select(b => b.Serialize()));
            return string.Join(";", AppSettings.ParseList(value));
        }

        // Proste formatowanie JSON (wcięcia), żeby plik dało się czytać i edytować.
        private static string Indent(string json)
        {
            StringBuilder sb = new StringBuilder();
            int level = 0;
            bool inString = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"' && (i == 0 || json[i - 1] != '\\')) inString = !inString;
                if (inString) { sb.Append(c); continue; }
                switch (c)
                {
                    case '{':
                    case '[':
                        sb.Append(c).Append('\n').Append(new string(' ', ++level * 2));
                        break;
                    case '}':
                    case ']':
                        sb.Append('\n').Append(new string(' ', --level * 2)).Append(c);
                        break;
                    case ',':
                        sb.Append(c).Append('\n').Append(new string(' ', level * 2));
                        break;
                    case ':':
                        sb.Append(": ");
                        break;
                    default:
                        sb.Append(c);
                        break;
                }
            }
            return sb.ToString() + "\n";
        }
    }
}
