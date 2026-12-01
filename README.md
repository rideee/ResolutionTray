# ResolutionTray

Mała aplikacja w zasobniku systemowym (tray), która zmienia rozdzielczość ekranu i częstotliwość odświeżania.

## Jak używać

- **Prawy (albo lewy) klik na ikonę** otwiera menu.
- **Rozdzielczość**: lista wszystkich trybów, które zgłasza sterownik (te same co w *Ustawienia → Ekran*). Bieżący tryb jest zaznaczony. Po kliknięciu rozdzielczość od razu się zmienia; aplikacja zostawia obecne odświeżanie, a jeśli nowa rozdzielczość go nie obsługuje, wybiera najwyższe dostępne.
- **Częstotliwość odświeżania** (podmenu): wartości Hz dostępne dla bieżącej rozdzielczości.
- Przy kilku monitorach każdy ekran ma własne podmenu.
- **Pytaj o potwierdzenie zmian**: po zmianie pojawia się okno „Zachować?”. Jeśli nic nie klikniesz, po 15 s wraca poprzedni tryb (tak samo jak w Windows). Chroni to przed czarnym ekranem.
- **Uruchamiaj razem z Windows**: wpis w `HKCU\...\CurrentVersion\Run`. Włącza się sam przy pierwszym uruchomieniu.

## Budowanie

Nie trzeba instalować Visual Studio ani .NET SDK. Skrypt używa kompilatora C#, który jest w każdym Windows (.NET Framework 4.x):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Wynik: `bin\ResolutionTray.exe`, jeden plik bez zależności. Możesz go przenieść gdzie chcesz. Przy następnym uruchomieniu aplikacja sama poprawi ścieżkę w autostarcie.

## Struktura

- `src/Program.cs`: cały kod (WinAPI `EnumDisplaySettings` / `ChangeDisplaySettingsEx`, menu w trayu, autostart)
- `src/app.manifest`: DPI awareness (ostra ikona i menu przy skalowaniu)
- `build.ps1`: generuje ikonę `src/app.ico` i kompiluje
