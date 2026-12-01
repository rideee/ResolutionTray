using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Text;
using Microsoft.Win32;

namespace ResolutionTray
{
    internal sealed class GpuInfo
    {
        public string Name, Vendor, DriverVersion, DriverVersionFriendly, DriverDate, VideoProcessor, PnpId;
        public long MemoryBytes;
    }

    // Dane z EDID monitora.
    internal sealed class EdidInfo
    {
        public string ManufacturerId, Manufacturer, ProductCode, Serial, Name, Version;
        public int Week, Year;
        public int WidthCm, HeightCm;
        public int NativeWidth, NativeHeight;
        public double NativeRefresh;

        public double DiagonalInches
        {
            get { return WidthCm > 0 && HeightCm > 0 ? Math.Sqrt(WidthCm * WidthCm + HeightCm * HeightCm) / 2.54 : 0; }
        }
    }

    internal static class SystemInfo
    {
        private const string ClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

        public static List<GpuInfo> GetGpus()
        {
            List<GpuInfo> list = new List<GpuInfo>();
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(
                    "SELECT Name, AdapterCompatibility, DriverVersion, DriverDate, VideoProcessor, PNPDeviceID, AdapterRAM FROM Win32_VideoController"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        GpuInfo g = new GpuInfo();
                        g.Name = mo["Name"] as string ?? "";
                        g.Vendor = mo["AdapterCompatibility"] as string ?? "";
                        g.DriverVersion = mo["DriverVersion"] as string ?? "";
                        g.VideoProcessor = mo["VideoProcessor"] as string ?? "";
                        g.PnpId = mo["PNPDeviceID"] as string ?? "";
                        string date = mo["DriverDate"] as string;
                        if (!string.IsNullOrEmpty(date) && date.Length >= 8)
                        {
                            DateTime dt;
                            if (DateTime.TryParseExact(date.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                                g.DriverDate = dt.ToString("d", CultureInfo.CurrentCulture);
                        }
                        object ram = mo["AdapterRAM"];
                        if (ram != null) g.MemoryBytes = Convert.ToInt64(ram);
                        // AdapterRAM jest ograniczone do 4 GB - dokładna wartość jest w rejestrze sterownika.
                        long reg = ReadRegistryMemory(g.Name);
                        if (reg > 0) g.MemoryBytes = reg;
                        g.DriverVersionFriendly = FriendlyDriverVersion(g);
                        list.Add(g);
                    }
                }
            }
            catch { }
            return list;
        }

        private static long ReadRegistryMemory(string name)
        {
            try
            {
                using (RegistryKey cls = Registry.LocalMachine.OpenSubKey(ClassKey))
                {
                    if (cls == null) return 0;
                    foreach (string sub in cls.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey k = cls.OpenSubKey(sub))
                            {
                                if (k == null || !string.Equals(k.GetValue("DriverDesc") as string, name, StringComparison.OrdinalIgnoreCase)) continue;
                                object v = k.GetValue("HardwareInformation.qwMemorySize");
                                if (v is long) return (long)v;
                                if (v is byte[] && ((byte[])v).Length >= 8) return BitConverter.ToInt64((byte[])v, 0);
                                v = k.GetValue("HardwareInformation.MemorySize");
                                if (v is int) return (uint)(int)v;
                                if (v is byte[] && ((byte[])v).Length >= 4) return BitConverter.ToUInt32((byte[])v, 0);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return 0;
        }

        // NVIDIA: 32.0.16.2140 -> 621.40
        private static string FriendlyDriverVersion(GpuInfo g)
        {
            if (g.PnpId.IndexOf("VEN_10DE", StringComparison.OrdinalIgnoreCase) < 0) return null;
            string digits = new string(g.DriverVersion.Where(char.IsDigit).ToArray());
            if (digits.Length < 5) return null;
            string last = digits.Substring(digits.Length - 5);
            return last.Substring(0, 3) + "." + last.Substring(3);
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "\u2014";
            double gb = bytes / (1024.0 * 1024 * 1024);
            return gb >= 1 ? gb.ToString("0.#", CultureInfo.CurrentCulture) + " GB" : (bytes / (1024 * 1024)) + " MB";
        }

        public static string WindowsVersion()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    string product = k.GetValue("ProductName") as string ?? "Windows";
                    string display = k.GetValue("DisplayVersion") as string ?? "";
                    string build = k.GetValue("CurrentBuild") as string ?? "";
                    int b;
                    // Windows 11 nadal ma w ProductName "Windows 10".
                    if (int.TryParse(build, out b) && b >= 22000) product = product.Replace("Windows 10", "Windows 11");
                    object ubr = k.GetValue("UBR");
                    return product + (display.Length > 0 ? " " + display : "") + "  (build " + build + (ubr is int ? "." + ubr : "") + ")";
                }
            }
            catch { return Environment.OSVersion.VersionString; }
        }

        // ---------------------------------------------------------- EDID

        // \\?\DISPLAY#SAM7179#5&abc&0&UID4352#{e6f07b5f-...} -> HKLM\...\Enum\DISPLAY\SAM7179\5&abc&0&UID4352\Device Parameters\EDID
        public static EdidInfo ReadEdid(string monitorDevicePath)
        {
            if (string.IsNullOrEmpty(monitorDevicePath)) return null;
            try
            {
                string path = monitorDevicePath;
                if (path.StartsWith(@"\\?\")) path = path.Substring(4);
                string[] parts = path.Split('#');
                if (parts.Length < 3) return null;
                string key = @"SYSTEM\CurrentControlSet\Enum\" + parts[0] + "\\" + parts[1] + "\\" + parts[2] + @"\Device Parameters";
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(key))
                {
                    byte[] edid = k == null ? null : k.GetValue("EDID") as byte[];
                    return edid != null ? ParseEdid(edid) : null;
                }
            }
            catch { return null; }
        }

        public static EdidInfo ParseEdid(byte[] e)
        {
            if (e.Length < 128 || e[0] != 0 || e[1] != 0xFF) return null;
            EdidInfo info = new EdidInfo();
            int m = (e[8] << 8) | e[9];
            info.ManufacturerId = new string(new[] { (char)('A' - 1 + ((m >> 10) & 31)), (char)('A' - 1 + ((m >> 5) & 31)), (char)('A' - 1 + (m & 31)) });
            info.Manufacturer = ManufacturerName(info.ManufacturerId);
            info.ProductCode = ((e[11] << 8) | e[10]).ToString("X4");
            uint serialNum = BitConverter.ToUInt32(e, 12);
            info.Week = e[16];
            info.Year = e[17] + 1990;
            info.Version = e[18] + "." + e[19];
            info.WidthCm = e[21];
            info.HeightCm = e[22];

            for (int d = 54; d <= 108; d += 18)
            {
                if (e[d] != 0 || e[d + 1] != 0)
                {
                    // Pierwszy szczegółowy opis taktowania = tryb natywny.
                    if (info.NativeWidth == 0)
                    {
                        int pixelClock = (e[d] | (e[d + 1] << 8)) * 10000;
                        int hActive = e[d + 2] | ((e[d + 4] & 0xF0) << 4);
                        int hBlank = e[d + 3] | ((e[d + 4] & 0x0F) << 8);
                        int vActive = e[d + 5] | ((e[d + 7] & 0xF0) << 4);
                        int vBlank = e[d + 6] | ((e[d + 7] & 0x0F) << 8);
                        info.NativeWidth = hActive;
                        info.NativeHeight = vActive;
                        long total = (long)(hActive + hBlank) * (vActive + vBlank);
                        if (total > 0) info.NativeRefresh = (double)pixelClock / total;
                    }
                    continue;
                }
                byte tag = e[d + 3];
                string text = Encoding.ASCII.GetString(e, d + 5, 13).Split('\n')[0].Trim();
                if (tag == 0xFC) info.Name = text;
                else if (tag == 0xFF) info.Serial = text;
            }
            if (string.IsNullOrEmpty(info.Serial) && serialNum != 0 && serialNum != 0x01010101) info.Serial = serialNum.ToString();
            return info;
        }

        private static string ManufacturerName(string id)
        {
            switch (id)
            {
                case "SAM": case "SEC": return "Samsung";
                case "DEL": return "Dell";
                case "GSM": case "LGD": return "LG";
                case "ACI": case "AUS": return "ASUS";
                case "AOC": return "AOC";
                case "BNQ": return "BenQ";
                case "ACR": return "Acer";
                case "HWP": case "HPN": return "HP";
                case "LEN": return "Lenovo";
                case "MSI": return "MSI";
                case "GBT": return "Gigabyte";
                case "PHL": return "Philips";
                case "VSC": return "ViewSonic";
                case "SNY": return "Sony";
                case "APP": return "Apple";
                case "IVM": return "iiyama";
                case "ENC": return "EIZO";
                case "AUO": return "AU Optronics";
                case "BOE": return "BOE";
                case "SHP": return "Sharp";
                case "CMN": return "Chimei Innolux";
                case "XMI": return "Xiaomi";
                case "HKC": return "HKC";
                case "KTC": return "KTC";
                default: return id;
            }
        }
    }
}
