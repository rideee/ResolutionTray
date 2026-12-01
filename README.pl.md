# ResolutionTray

[English](README.md) | **Polski**

Mała aplikacja w zasobniku systemowym Windows (tray), która zmienia rozdzielczość ekranu i częstotliwość odświeżania jednym kliknięciem.

## Funkcje

- **Lista rozdzielczości**: wszystkie tryby, które zgłasza sterownik karty graficznej. To te same opcje co w *Ustawienia → System → Ekran*. Bieżąca rozdzielczość jest zaznaczona, a kliknięcie innej od razu ją włącza.
- **Zachowuje odświeżanie**: po zmianie rozdzielczości obecne Hz zostają, jeśli nowa rozdzielczość je obsługuje. Jeśli nie, aplikacja wybiera najwyższe dostępne.
- **Podmenu częstotliwości odświeżania**: wszystkie wartości Hz dostępne dla bieżącej rozdzielczości.
- **Kilka monitorów**: każdy ekran ma własne podmenu.
- **Bezpieczna zmiana**: po każdej zmianie pojawia się okno „Zachować te ustawienia ekranu?”. Jeśli nie potwierdzisz w ciągu 15 s, wraca poprzedni tryb, tak jak w Windows. To chroni przed czarnym ekranem. Okno można wyłączyć w menu.
- **Start razem z Windows**: autostart włącza się przy pierwszym uruchomieniu i można go wyłączyć w menu.
- **Jeden plik bez zależności**: mały `.exe`, który działa na każdym Windows 10/11 bez instalowania czegokolwiek.

## Użycie

Kliknij prawym (albo lewym) przyciskiem ikonę monitora w zasobniku systemowym, żeby otworzyć menu.

| Pozycja menu | Działanie |
|---|---|
| *Rozdzielczości* | Kliknięcie przełącza na wybraną |
| **Częstotliwość odświeżania** | Wybór Hz dla bieżącej rozdzielczości |
| **Pytaj o potwierdzenie zmian** | Włącza lub wyłącza 15-sekundowe okno potwierdzenia |
| **Uruchamiaj razem z Windows** | Włącza lub wyłącza autostart |
| **Ustawienia ekranu Windows…** | Otwiera ustawienia ekranu Windows |
| **Zamknij** | Zamyka aplikację |

## Budowanie

Nie potrzebujesz Visual Studio ani .NET SDK. Skrypt używa kompilatora C#, który jest w każdym Windows (.NET Framework 4.x):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Wynik to `bin\ResolutionTray.exe`. Możesz go przenieść w dowolne miejsce. Przy następnym uruchomieniu aplikacja sama poprawi ścieżkę w autostarcie.

## Jak to działa

- Tryby ekranu pochodzą z WinAPI `EnumDisplaySettings`. Lista pomija tryby z przeplotem, tryby w innej głębi kolorów i tryby poniżej 800×600, tak jak Ustawienia Windows.
- Tryby są ustawiane przez `ChangeDisplaySettingsEx`. Każdy tryb jest najpierw sprawdzany flagą `CDS_TEST`, a potem ustawiany i zapisywany z `CDS_UPDATEREGISTRY`.
- Autostart to wartość w `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Ustawienia aplikacji są zapisane w `HKCU\Software\ResolutionTray`.

## Struktura projektu

- `src/Program.cs`: cały kod (wywołania WinAPI, menu w trayu, okno potwierdzenia, autostart)
- `src/app.manifest`: obsługa DPI dla każdego monitora, żeby ikona i menu były ostre przy skalowaniu
- `build.ps1`: generuje ikonę (`src/app.ico`) i kompiluje aplikację

## Odinstalowanie

1. Wyłącz w menu **Uruchamiaj razem z Windows**.
2. Zamknij aplikację.
3. Usuń plik `.exe`.
4. Opcjonalnie usuń klucz rejestru `HKCU\Software\ResolutionTray`.
