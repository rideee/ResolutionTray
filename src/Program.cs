// ResolutionTray - zmiana rozdzielczości i częstotliwości odświeżania z zasobnika systemowego.
// Kompilowane kompilatorem C# z .NET Framework 4.x (składnia C# 5) - patrz build.ps1.

using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Rid's Resolution Tray")]
[assembly: AssemblyProduct("Rid's Resolution Tray")]
[assembly: AssemblyDescription("Display manager in the system tray: resolution, refresh rate, GPU scaling, hotkeys")]
[assembly: AssemblyVersion("2.3.0.0")]
[assembly: AssemblyFileVersion("2.3.0.0")]

namespace ResolutionTray
{
    internal static class AppInfo
    {
        // Nazwa wyświetlana. Plik .exe, klucze rejestru i repozytorium zostają jako "ResolutionTray".
        public const string Name = "Rid's Resolution Tray";
    }

    internal static class Program
    {
        private const string MutexName = @"Local\ResolutionTray_SingleInstance";
        private const string ShowEventName = @"Local\ResolutionTray_Show";

        // Argumenty:
        //   --tray                 start bez okna (autostart)
        //   --nv-apply ...         zapis własnych rozdzielczości (uruchamiane z uprawnieniami administratora)
        //   --nv-restart           ponowne uruchomienie sterownika NVIDIA (jw.)
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--nv-apply") return NvModes.RunElevatedApply(args);
            if (args.Length > 0 && args[0] == "--nv-restart") return NvModes.RestartDrivers() ? NvModes.ExitOk : NvModes.ExitRestartFailed;

            bool trayOnly = args.Contains("--tray");
            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Program już działa - pokaż jego okno.
                    try { using (EventWaitHandle ev = EventWaitHandle.OpenExisting(ShowEventName)) ev.Set(); }
                    catch { }
                    return 0;
                }

                using (EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);

                    try { AppSettings.InitAutoStart(); } catch { }

                    Application.Run(new TrayApp(!trayOnly, showEvent));
                }
            }
            return 0;
        }
    }
}
