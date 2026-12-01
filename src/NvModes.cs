using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using Microsoft.Win32;

namespace ResolutionTray
{
    // Własne rozdzielczości na kartach NVIDIA.
    //
    // Sterownik NVIDIA trzyma w rejestrze (wartość NV_Modes w kluczu karty) listę trybów, które
    // udostępnia jako rozdzielczości pulpitu skalowane przez GPU. Monitor dostaje wtedy zawsze swój
    // natywny sygnał (np. 5120x1440 @ 240 Hz), a karta skaluje obraz - dlatego takie tryby mają pełne
    // odświeżanie. Dopisanie własnej rozdzielczości do tej listy daje ten sam efekt.
    // Zapis wymaga uprawnień administratora, a zmiana działa po ponownym uruchomieniu sterownika.
    internal static class NvModes
    {
        private const string ClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
        private const string ValueName = "NV_Modes";
        private const string Marker = "{*}S";

        public const int ExitOk = 0;
        public const int ExitNoNvidia = 10;
        public const int ExitRegistryError = 11;
        public const int ExitRestartFailed = 12;

        // Podklucze kart z wartością NV_Modes (np. "0000").
        private static List<string> AdapterKeys()
        {
            List<string> result = new List<string>();
            try
            {
                using (RegistryKey cls = Registry.LocalMachine.OpenSubKey(ClassKey))
                {
                    if (cls == null) return result;
                    foreach (string name in cls.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey k = cls.OpenSubKey(name))
                            {
                                if (k != null && k.GetValue(ValueName) is string[]) result.Add(name);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return result;
        }

        public static bool IsAvailable()
        {
            return AdapterKeys().Count > 0;
        }

        private static string[] ReadValue(string adapter)
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(ClassKey + "\\" + adapter))
                return k == null ? null : k.GetValue(ValueName) as string[];
        }

        // Rozdzielczości obecne na liście {*}S (dowolnej karty NVIDIA), np. "2560x1440".
        public static HashSet<string> ReadPresent()
        {
            HashSet<string> set = new HashSet<string>();
            foreach (string a in AdapterKeys())
            {
                string[] v;
                try { v = ReadValue(a); } catch { continue; }
                if (v == null) continue;
                foreach (string s in v)
                {
                    int idx = s.IndexOf(Marker, StringComparison.Ordinal);
                    if (idx < 0) continue;
                    int eq = s.IndexOf('=', idx);
                    if (eq < 0) continue;
                    foreach (string t in s.Substring(idx + Marker.Length, eq - idx - Marker.Length).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string key = ResKey(t);
                        if (key != null) set.Add(key);
                    }
                }
            }
            return set;
        }

        // Kopia zapasowa oryginalnej wartości (przed pierwszą zmianą).
        public static void BackupOnce(string path)
        {
            if (File.Exists(path)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            List<string> lines = new List<string>();
            lines.Add("Kopia zapasowa NV_Modes sprzed pierwszej zmiany przez ResolutionTray (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")");
            foreach (string a in AdapterKeys())
            {
                lines.Add("");
                lines.Add("[HKLM\\" + ClassKey + "\\" + a + "] " + ValueName + ":");
                string[] v = ReadValue(a);
                if (v != null) lines.AddRange(v);
            }
            File.WriteAllLines(path, lines);
        }

        // "1280x720x32,64" -> "1280x720"
        private static string ResKey(string token)
        {
            string[] p = token.Split('x');
            int w, h;
            if (p.Length >= 2 && int.TryParse(p[0], out w) && int.TryParse(p[1], out h)) return w + "x" + h;
            return null;
        }

        // Dopisuje / usuwa rozdzielczości na liście {*}S. Nie dotyka pozostałych wpisów.
        public static string[] Modify(string[] values, ICollection<string> add, ICollection<string> remove)
        {
            List<string> list = values.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                string s = list[i];
                int idx = s.IndexOf(Marker, StringComparison.Ordinal);
                if (idx < 0) continue;
                int eq = s.IndexOf('=', idx);
                if (eq < 0) continue;

                List<string> tokens = s.Substring(idx + Marker.Length, eq - idx - Marker.Length)
                    .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                tokens.RemoveAll(t => remove.Contains(ResKey(t)) && !add.Contains(ResKey(t)));
                foreach (string a in add)
                {
                    if (!tokens.Any(t => ResKey(t) == a)) tokens.Add(a + "x32,64");
                }
                list[i] = s.Substring(0, idx + Marker.Length) + " " + string.Join(" ", tokens) + s.Substring(eq);
                return list.ToArray();
            }
            if (add.Count > 0) list.Add(Marker + " " + string.Join(" ", add.Select(a => a + "x32,64")) + "=1;");
            return list.ToArray();
        }

        // ---------------------------------------------------------- Część uruchamiana z uprawnieniami administratora

        // ResolutionTray.exe --nv-apply <dodaj|-> <usuń|-> [--restart-driver]
        public static int RunElevatedApply(string[] args)
        {
            if (args.Length < 3) return ExitRegistryError;
            List<string> add = args[1] == "-" ? new List<string>() : AppSettings.ParseList(args[1]);
            List<string> remove = args[2] == "-" ? new List<string>() : AppSettings.ParseList(args[2]);
            bool restart = args.Contains("--restart-driver");

            List<string> adapters = AdapterKeys();
            if (adapters.Count == 0) return ExitNoNvidia;
            try
            {
                foreach (string a in adapters)
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(ClassKey + "\\" + a, true))
                    {
                        string[] v = k.GetValue(ValueName) as string[];
                        if (v == null) continue;
                        k.SetValue(ValueName, Modify(v, add, remove), RegistryValueKind.MultiString);
                    }
                }
            }
            catch
            {
                return ExitRegistryError;
            }

            if (restart && !RestartDrivers()) return ExitRestartFailed;
            return ExitOk;
        }

        // Ponowne uruchomienie sterownika karty NVIDIA (pnputil /restart-device). Ekran gaśnie na kilka sekund.
        public static bool RestartDrivers()
        {
            List<string> ids = new List<string>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT PNPDeviceID FROM Win32_VideoController"))
                {
                    foreach (ManagementObject mo in searcher.Get())
                    {
                        string id = mo["PNPDeviceID"] as string;
                        if (id != null && id.StartsWith(@"PCI\VEN_10DE", StringComparison.OrdinalIgnoreCase)) ids.Add(id);
                    }
                }
            }
            catch { return false; }
            if (ids.Count == 0) return false;

            bool ok = true;
            foreach (string id in ids)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "pnputil.exe"),
                        "/restart-device \"" + id + "\"");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using (Process p = Process.Start(psi))
                    {
                        if (!p.WaitForExit(90000) || p.ExitCode != 0) ok = false;
                    }
                }
                catch { ok = false; }
            }
            return ok;
        }

        public static string ExitText(int code)
        {
            switch (code)
            {
                case ExitOk: return L.T("Gotowe.", "Done.");
                case ExitNoNvidia: return L.T("Nie znaleziono karty NVIDIA z listą trybów (NV_Modes).", "No NVIDIA card with a mode list (NV_Modes) was found.");
                case ExitRegistryError: return L.T("Nie udało się zapisać listy trybów w rejestrze sterownika.", "Could not write the mode list to the driver registry.");
                case ExitRestartFailed: return L.T("Zapisano, ale nie udało się ponownie uruchomić sterownika. Uruchom ponownie komputer.", "Saved, but the driver could not be restarted. Restart your computer.");
                default: return L.T("Nieznany błąd (kod ", "Unknown error (code ") + code + ").";
            }
        }
    }
}
