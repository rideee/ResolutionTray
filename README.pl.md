# Rid's Resolution Tray

[English](README.md) | **Polski**

Menedżer ekranów dla Windows działający w zasobniku systemowym (tray). Zmieniasz rozdzielczość i częstotliwość odświeżania jednym kliknięciem, z nakładki z ulubionymi albo globalnym skrótem - zawsze z pełnym odświeżaniem monitora dzięki skalowaniu na GPU. Pokazuje też szczegóły monitora i karty graficznej oraz obsługuje własne rozdzielczości na kartach NVIDIA.

<p align="center">
  <img src="docs/screenshots/pl/displays.png" alt="Okno główne - ekran Monitory" width="860">
</p>

## Pobieranie i instalacja

Nie musisz niczego budować. Gotowy plik `.exe` jest dołączony do każdego [wydania (release)](https://github.com/rideee/ResolutionTray/releases/latest).

### Sposób 1: jedna komenda (polecany)

Otwórz **PowerShell** (naciśnij Win, wpisz `powershell`, naciśnij Enter), wklej tę linię i naciśnij Enter:

```powershell
irm https://raw.githubusercontent.com/rideee/ResolutionTray/main/install.ps1 | iex
```

Skrypt pobiera najnowsze wydanie, sprawdza jego sumę kontrolną SHA-256, instaluje je w `%LOCALAPPDATA%\Programs\ResolutionTray`, dodaje skrót w menu Start i uruchamia aplikację. Nie potrzebuje uprawnień administratora. Ta sama komenda służy też do aktualizacji.

### Sposób 2: ręczne pobranie

1. Otwórz [najnowsze wydanie](https://github.com/rideee/ResolutionTray/releases/latest) i pobierz **`ResolutionTray.exe`** (albo plik `.zip` z tym samym plikiem).
2. Przenieś go do folderu, w którym zostanie na stałe, np. `%LOCALAPPDATA%\Programs\ResolutionTray`. Aplikacja uruchamia się razem z Windows z tego miejsca, więc nie zostawiaj jej w Pobranych.
3. Kliknij dwukrotnie `ResolutionTray.exe`.
4. Jeśli Windows pokaże **„System Windows ochronił ten komputer”**, kliknij **Więcej informacji → Uruchom mimo to**. Ostrzeżenie pojawia się, bo aplikacja nie jest podpisana cyfrowo. Jeśli pobrałeś `.zip`, możesz przed rozpakowaniem kliknąć go prawym przyciskiem → **Właściwości → Odblokuj**.

### Po pierwszym uruchomieniu

- Otworzy się okno główne, a przy zegarze pojawi się ikona monitora. Jeśli jej nie widać, kliknij strzałkę **^** i przeciągnij ikonę na pasek zadań.
- Aplikacja dodaje się do autostartu Windows i od tej pory uruchamia się po cichu w trayu.
- Prawy klik na ikonę otwiera menu rozdzielczości, dwuklik otwiera okno, a **Win + `** pokazuje nakładkę z ulubionymi.

### Aktualizacja i odinstalowanie

- **Aktualizacja**: uruchom ponownie komendę instalacji albo zamknij aplikację (**Zamknij** w menu w trayu) i podmień plik `.exe` na nowy.
- **Odinstalowanie**: patrz sekcja [Odinstalowanie](#odinstalowanie) albo uruchom:

  ```powershell
  & ([scriptblock]::Create((irm https://raw.githubusercontent.com/rideee/ResolutionTray/main/install.ps1))) -Uninstall
  ```

## Funkcje

- **Menu w trayu** (prawy klik na ikonę): wszystkie rozdzielczości, które zgłasza sterownik karty graficznej, czyli te same co w *Ustawienia → System → Ekran*. Kliknięcie od razu zmienia rozdzielczość, a odświeżanie wybierasz w podmenu.
- **Zawsze pełne odświeżanie**: monitor dostaje cały czas swój natywny sygnał (np. 5120×1440 @ 240 Hz), a zmienia się tylko rozdzielczość pulpitu. Szczegóły w sekcji [Zawsze natywny sygnał](#zawsze-natywny-sygnał-skalowanie-gpu).
- **Ulubione**: kliknij serduszko przy rozdzielczości. Gdy masz co najmniej jedną ulubioną, menu w trayu pokazuje tylko ulubione i natywną rozdzielczość monitora (reszta jest w podmenu „Wszystkie rozdzielczości”). Można to wyłączyć w Opcjach.
- **Nakładka z ulubionymi**: **Win + `** (do zmiany) pokazuje ulubione rozdzielczości jako kafelki na środku ekranu, zawsze na wierzchu. Każdy kafelek podaje rozdzielczość, proporcje, megapiksele i liczbę pikseli. Wybierasz myszą, strzałkami albo Tab i Enterem, albo numerem kafelka (1-9). Esc zamyka nakładkę.
- **Skróty klawiszowe**: przypisz globalną kombinację klawiszy (np. Ctrl + Alt + 1) do konkretnej rozdzielczości i odświeżania. Działa w całym systemie, także w grach. Jednym kliknięciem przypiszesz Ctrl + Alt + 1…9 do ulubionych.
- **Okno główne** (dwuklik na ikonę) z menu bocznym:
  - **Monitory**: wszystkie podłączone monitory z prawdziwą nazwą (z EDID, np. „Odyssey G95C”), rozdzielczością pulpitu, faktycznym sygnałem do monitora, złączem i skalowaniem, a do tego lista rozdzielczości z proporcjami, odświeżaniem i oznaczeniami (bieżąca, natywna, własna),
  - **Skróty klawiszowe**: skrót nakładki i Twoje skróty do rozdzielczości,
  - **Własne rozdzielczości** (tylko NVIDIA),
  - **Sprzęt**: szczegóły monitora z EDID (producent, model, numer seryjny, data produkcji, rozmiar), karty graficznej (wersja sterownika, VRAM, identyfikator PCI) i wersja Windows, z przyciskiem „Kopiuj do schowka”,
  - **Opcje**, **Info** i **Pomoc**.
- **Własne rozdzielczości** (**tylko NVIDIA**): dodajesz dowolną rozdzielczość do natywnej włącznie. Działa ona z pełnym odświeżaniem, np. 240 Hz. Szczegóły w sekcji [Własne rozdzielczości](#własne-rozdzielczości-tylko-nvidia).
- **Bezpieczna zmiana**: po każdej zmianie pojawia się okno „Zachować te ustawienia ekranu?”. Jeśli nie potwierdzisz na czas (10, 15 albo 30 s, do ustawienia w Opcjach), wraca poprzedni tryb, tak jak w Windows.
- **Eksport i import konfiguracji**: wszystkie ustawienia, ulubione, skróty i własne rozdzielczości w pliku JSON, który można później wczytać, np. po reinstalacji Windows.
- **Angielski i polski**: domyślnie angielski, a polski, gdy Windows jest po polsku. Język można też wybrać w Opcjach.
- **Ciemny motyw** (domyślny), jasny albo zgodny z systemem. Motyw obejmuje okno, okna dialogowe, nakładkę i menu w trayu.
- **Start razem z Windows**: przy starcie systemu aplikacja trafia od razu do traya, bez otwierania okna.
- **Kilka monitorów**: obsługiwane.
- **Jeden plik bez zależności**: jeden `.exe` (ok. 200 KB), który działa na każdym Windows 10/11 bez instalowania czegokolwiek.

## Zrzuty ekranu

<table>
  <tr>
    <td colspan="2" align="center"><img src="docs/screenshots/pl/overlay.png" alt="Nakładka z ulubionymi" width="820"><br><b>Nakładka z ulubionymi</b> (Win + `)</td>
  </tr>
  <tr>
    <td align="center" width="50%"><img src="docs/screenshots/pl/tray-menu.png" alt="Menu w trayu" width="260"><br><b>Menu w trayu</b> z ulubionymi</td>
    <td align="center" width="50%"><img src="docs/screenshots/pl/hotkeys.png" alt="Skróty klawiszowe" width="420"><br><b>Skróty klawiszowe</b></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/screenshots/pl/custom-resolutions.png" alt="Własne rozdzielczości" width="420"><br><b>Własne rozdzielczości</b> (tylko NVIDIA)</td>
    <td align="center"><img src="docs/screenshots/pl/options.png" alt="Opcje" width="420"><br><b>Opcje</b></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/screenshots/pl/displays-light.png" alt="Jasny motyw" width="420"><br><b>Jasny motyw</b></td>
    <td align="center"><img src="docs/screenshots/pl/help.png" alt="Pomoc" width="420"><br><b>Pomoc</b></td>
  </tr>
</table>

## Użycie
| Akcja | Działanie |
|---|---|
| Prawy klik na ikonę w trayu | Menu z rozdzielczościami, odświeżaniem i szybkimi ustawieniami |
| Dwuklik na ikonę w trayu | Otwiera okno główne |
| **Win + `** | Otwiera nakładkę z ulubionymi (do zmiany w sekcji Skróty klawiszowe) |
| Twoje skróty (np. Ctrl + Alt + 1) | Od razu przełączają na przypisaną rozdzielczość |
| Ponowne uruchomienie `.exe` | Otwiera okno już działającej kopii |

## Zawsze natywny sygnał (skalowanie GPU)

Ta opcja jest domyślnie włączona (Opcje → Zmiana rozdzielczości). Gdy jest włączona, monitor zawsze dostaje swój natywny sygnał (np. 5120×1440 @ 240 Hz), a zmienia się tylko rozdzielczość pulpitu. Obraz skaluje karta graficzna, więc każda rozdzielczość działa z pełnym odświeżaniem, także taka, którą sam monitor przyjąłby tylko w 60 Hz. Gry i pulpit renderują się w wybranej rozdzielczości.

Jak to działa: aplikacja używa API DisplayConfig w Windows (`SetDisplayConfig`). Zmienia tylko tryb źródła (pulpit), a tryb celu (sygnał do monitora) zostawia w natywnym taktowaniu ze skalowaniem na GPU. Ustawienia Windows robią to samo.

Możesz wybrać sposób skalowania: **z zachowaniem proporcji** (czarne pasy), **rozciągnięty** albo **wyśrodkowany** (bez skalowania). Ekran Monitory pokazuje zarówno rozdzielczość pulpitu, jak i faktyczny sygnał wysyłany do monitora.

To działa na każdej karcie graficznej. Zakres rozdzielczości zależy od tego, co udostępnia sterownik.

## Własne rozdzielczości (tylko NVIDIA)

Sterownik NVIDIA przyjmuje tylko rozdzielczości pulpitu ze swojej listy trybów, którą trzyma w rejestrze (wartość `NV_Modes` w kluczu karty graficznej). Aplikacja dopisuje Twoje rozdzielczości do tej listy. Razem z opcją natywnego sygnału działają one z pełnym odświeżaniem.

1. W sekcji **Własne rozdzielczości** wpisz szerokość i wysokość, a potem kliknij **Dodaj**.
2. Kliknij **Zapisz w sterowniku**. Windows poprosi o uprawnienia administratora.
3. Wybierz **Zapisz i uruchom ponownie sterownik**. Ekran zgaśnie na kilka sekund, a otwarte gry mogą się zamknąć. Działa też restart komputera.

Uwagi:

- Własna rozdzielczość nie może być większa od natywnej w żadnym wymiarze, bo karta może obraz tylko pomniejszać.
- Przed pierwszą zmianą oryginalna wartość `NV_Modes` jest zapisywana w `%LOCALAPPDATA%\ResolutionTray\NV_Modes_backup.txt`.
- Aplikacja usuwa tylko wpisy, które sama dodała. Nigdy nie rusza domyślnych trybów sterownika.
- Aktualizacja sterownika może wyczyścić listę. Wtedy kliknij ponownie **Zapisz w sterowniku**.
- Karty AMD i Intel nie są jeszcze obsługiwane w zakresie własnych rozdzielczości. Cała reszta (zmiana trybów, natywny sygnał, ulubione, skróty, nakładka) działa na każdej karcie.

## Lista zmian i plany

Co zmieniło się w każdej wersji i co jest planowane, znajdziesz w [CHANGELOG.pl.md](CHANGELOG.pl.md).

## Wymagania

- Windows 10 albo 11.
- .NET Framework 4.8, który jest wbudowany w Windows 10 (1903+) i Windows 11.
- Własne rozdzielczości: karta graficzna NVIDIA.

## Budowanie

Tylko jeśli chcesz zbudować aplikację samodzielnie - w [wydaniach](https://github.com/rideee/ResolutionTray/releases) jest gotowy `.exe`. Nie potrzebujesz Visual Studio ani .NET SDK. Skrypt używa kompilatora C#, który jest w każdym Windows (.NET Framework 4.x):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Wynik to `bin\ResolutionTray.exe`. Możesz go przenieść w dowolne miejsce. Przy następnym uruchomieniu aplikacja sama poprawi ścieżkę w autostarcie.

## Struktura projektu

| Plik | Zawartość |
|---|---|
| `src/Program.cs` | Start, nazwa aplikacji, jedna kopia programu, argumenty |
| `src/TrayApp.cs` | Ikona i menu w trayu, obsługa skrótów |
| `src/MainForm.cs` | Okno główne: menu boczne, Monitory, Własne rozdzielczości, Opcje, Info, Pomoc |
| `src/MainForm.Pages.cs` | Ekrany Skróty klawiszowe i Sprzęt, eksport i import konfiguracji |
| `src/Overlay.cs` | Nakładka z ulubionymi (kafelki, obsługa klawiatury i myszy) |
| `src/Hotkeys.cs` | Globalne skróty (RegisterHotKey), pole skrótu i lista |
| `src/Display.cs` | Wykrywanie monitorów i trybów, zmiana trybu, skalowanie GPU (DisplayConfig) |
| `src/NvModes.cs` | Własne rozdzielczości na kartach NVIDIA (`NV_Modes`) |
| `src/SystemInfo.cs` | Dane karty graficznej (WMI, rejestr), odczyt EDID, wersja Windows |
| `src/ConfigFile.cs` | Eksport i import konfiguracji (JSON) |
| `src/Settings.cs` | Ustawienia i autostart |
| `src/Lang.cs` | Tłumaczenia angielskie i polskie |
| `src/Theme.cs` | Motyw ciemny i jasny, wygląd menu |
| `src/Controls.cs` | Kontrolki w kolorach motywu (przyciski, listy, karty, nawigacja) |
| `src/Dialogs.cs` | Okna dialogowe i potwierdzanie zmiany trybu |
| `src/Native.cs` | Deklaracje WinAPI |
| `build.ps1` | Generuje ikonę i kompiluje aplikację |
| `install.ps1` | Instalacja, aktualizacja i odinstalowanie najnowszego wydania |

Ustawienia są zapisane w `HKCU\Software\ResolutionTray`. Autostart to wartość w `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Odinstalowanie

1. Jeśli dodałeś własne rozdzielczości, usuń je w sekcji **Własne rozdzielczości** i kliknij **Zapisz w sterowniku**.
2. Wyłącz **Uruchamiaj razem z Windows** w Opcjach → System.
3. Zamknij aplikację (**Zamknij** w menu w trayu).
4. Usuń plik `.exe`.
5. Opcjonalnie usuń klucz rejestru `HKCU\Software\ResolutionTray` i folder `%LOCALAPPDATA%\ResolutionTray`.

Jeśli instalowałeś skryptem, kroki 2-4 wykona `install.ps1 -Uninstall` (patrz [Aktualizacja i odinstalowanie](#aktualizacja-i-odinstalowanie)).
