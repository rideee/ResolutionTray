# Rid's Resolution Tray

[English](README.md) | **Polski**

Mała aplikacja w zasobniku systemowym Windows (tray), która zmienia rozdzielczość ekranu i częstotliwość odświeżania. Ma też okno główne ze szczegółami monitorów i obsługę własnych rozdzielczości na kartach NVIDIA.

## Funkcje

- **Menu w trayu** (prawy klik): wszystkie rozdzielczości, które zgłasza sterownik karty graficznej, czyli te same co w *Ustawienia → System → Ekran*. Kliknięcie od razu zmienia rozdzielczość, a odświeżanie wybierasz w podmenu.
- **Okno główne** (dwuklik na ikonę):
  - wszystkie podłączone monitory z prawdziwą nazwą (z EDID, np. „Odyssey G95C”), złączem, dokładnym odświeżaniem, natywną rozdzielczością, skalowaniem, orientacją i pozycją na pulpicie,
  - lista rozdzielczości z proporcjami, dostępnymi Hz i oznaczeniami (bieżąca, natywna, własna),
  - wybór częstotliwości odświeżania i przycisk „Zastosuj”. Dwuklik na rozdzielczość od razu ją ustawia.
- **Ulubione**: kliknij serduszko przy rozdzielczości. Gdy masz co najmniej jedną ulubioną, menu w trayu pokazuje tylko ulubione i natywną rozdzielczość monitora (reszta jest w podmenu „Wszystkie rozdzielczości”). Można to wyłączyć w Opcjach.
- **Menu boczne** w oknie głównym z ekranami: Monitory, Własne rozdzielczości, Opcje, Info i Pomoc.
- **Skróty klawiszowe**: przypisz globalną kombinację klawiszy (np. Ctrl + Alt + 1) do konkretnej rozdzielczości i odświeżania. Działa w całym systemie, także w grach. Jednym kliknięciem przypiszesz Ctrl + Alt + 1…9 do ulubionych.
- **Nakładka z ulubionymi**: skrót (domyślnie Ctrl + Alt + Spacja, do zmiany) pokazuje ulubione rozdzielczości jako kafelki na środku ekranu, zawsze na wierzchu. Każdy kafelek podaje rozdzielczość, proporcje, megapiksele i liczbę pikseli. Wybierasz myszą, strzałkami albo Tab i Enterem, albo numerem kafelka (1-9). Esc zamyka nakładkę.
- **Ekran Sprzęt**: szczegóły monitora z EDID (producent, model, numer seryjny, data produkcji, rozmiar), karty graficznej (wersja sterownika, VRAM, identyfikator PCI) i wersja Windows, z przyciskiem „Kopiuj do schowka”.
- **Eksport i import konfiguracji**: wszystkie ustawienia, ulubione, skróty i własne rozdzielczości w pliku JSON, który można później wczytać.
- **Angielski i polski**: domyślnie angielski, a polski, gdy Windows jest po polsku. Język można też wybrać w Opcjach.
- **Własne rozdzielczości** (**tylko NVIDIA**): dodajesz dowolną rozdzielczość do natywnej włącznie. Działa ona z pełnym odświeżaniem, np. 240 Hz (opis w sekcji [Jak działają własne rozdzielczości](#jak-działają-własne-rozdzielczości-tylko-nvidia)).
- **Ciemny motyw** (domyślny), jasny albo zgodny z systemem. Motyw obejmuje okno, okna dialogowe i menu w trayu.
- **Bezpieczna zmiana**: po każdej zmianie pojawia się okno „Zachować te ustawienia ekranu?”. Jeśli nie potwierdzisz w ciągu 15 s, wraca poprzedni tryb, tak jak w Windows.
- **Start razem z Windows**: przy starcie systemu aplikacja trafia od razu do traya, bez otwierania okna.
- **Kilka monitorów**: obsługiwane.
- **Jeden plik bez zależności**: mały `.exe`, który działa na każdym Windows 10/11 bez instalowania czegokolwiek.

## Użycie

| Akcja | Działanie |
|---|---|
| Prawy klik na ikonę w trayu | Menu z rozdzielczościami, odświeżaniem i ustawieniami |
| Dwuklik na ikonę w trayu | Otwiera okno główne |
| Ponowne uruchomienie `.exe` | Otwiera okno już działającej kopii |

## Zawsze natywny sygnał (skalowanie GPU)

Ta opcja jest domyślnie włączona. Gdy jest włączona, monitor zawsze dostaje swój natywny sygnał (np. 5120×1440 @ 240 Hz), a zmienia się tylko rozdzielczość pulpitu. Obraz skaluje karta graficzna, więc każda rozdzielczość działa z pełnym odświeżaniem, także taka, którą sam monitor przyjąłby tylko w 60 Hz. Gry i pulpit renderują się w wybranej rozdzielczości.

Jak to działa: aplikacja używa API DisplayConfig w Windows (`SetDisplayConfig`). Zmienia tylko tryb źródła (pulpit), a tryb celu (sygnał do monitora) zostawia w natywnym taktowaniu ze skalowaniem na GPU. Ustawienia Windows robią to samo.

Możesz wybrać sposób skalowania: **z zachowaniem proporcji** (czarne pasy), **rozciągnięty** albo **wyśrodkowany** (bez skalowania). Okno główne pokazuje zarówno rozdzielczość pulpitu, jak i faktyczny sygnał wysyłany do monitora.

## Jak działają własne rozdzielczości (tylko NVIDIA)

Sterownik NVIDIA przyjmuje tylko rozdzielczości pulpitu ze swojej listy trybów, którą trzyma w rejestrze (wartość `NV_Modes` w kluczu karty graficznej). ResolutionTray dopisuje Twoje rozdzielczości do tej listy. Razem z opcją **Zawsze natywny sygnał** działają one z pełnym odświeżaniem.

1. W zakładce **Własne rozdzielczości** wpisz szerokość i wysokość, a potem kliknij **Dodaj**.
2. Kliknij **Zapisz w sterowniku**. Windows poprosi o uprawnienia administratora.
3. Nowe rozdzielczości pojawią się po ponownym uruchomieniu sterownika. Aplikacja może zrobić to za Ciebie: ekran zgaśnie na kilka sekund, a otwarte gry mogą się zamknąć. Działa też restart komputera.

Uwagi:

- Własna rozdzielczość nie może być większa od natywnej w żadnym wymiarze, bo karta może obraz tylko pomniejszać.
- Przed pierwszą zmianą oryginalna wartość `NV_Modes` jest zapisywana w `%LOCALAPPDATA%\ResolutionTray\NV_Modes_backup.txt`.
- Aplikacja usuwa tylko wpisy, które sama dodała. Nigdy nie rusza domyślnych trybów sterownika.
- Aktualizacja sterownika może wyczyścić listę. Wtedy kliknij ponownie **Zapisz w sterowniku**.
- Karty AMD i Intel nie są jeszcze obsługiwane w zakresie własnych rozdzielczości. Cała reszta (zmiana trybów, natywny sygnał, ulubione, skróty) działa na każdej karcie.

## Budowanie

Nie potrzebujesz Visual Studio ani .NET SDK. Skrypt używa kompilatora C#, który jest w każdym Windows (.NET Framework 4.x):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Wynik to `bin\ResolutionTray.exe`. Możesz go przenieść w dowolne miejsce. Przy następnym uruchomieniu aplikacja sama poprawi ścieżkę w autostarcie.

## Struktura projektu

| Plik | Zawartość |
|---|---|
| `src/Program.cs` | Start, jedna kopia programu, argumenty |
| `src/TrayApp.cs` | Ikona i menu w trayu |
| `src/MainForm.cs` | Okno główne: nawigacja, Monitory, Własne rozdzielczości, Opcje, Info, Pomoc |
| `src/MainForm.Pages.cs` | Ekrany Skróty klawiszowe i Sprzęt, eksport i import konfiguracji |
| `src/Overlay.cs` | Nakładka z ulubionymi (kafelki, obsługa klawiatury i myszy) |
| `src/Hotkeys.cs` | Globalne skróty (RegisterHotKey), pole skrótu i lista |
| `src/SystemInfo.cs` | Dane karty graficznej (WMI, rejestr), odczyt EDID, wersja Windows |
| `src/ConfigFile.cs` | Eksport i import konfiguracji (JSON) |
| `src/Lang.cs` | Tłumaczenia polskie i angielskie |
| `src/Display.cs` | Wykrywanie monitorów i trybów, zmiana trybu |
| `src/NvModes.cs` | Własne rozdzielczości na kartach NVIDIA (`NV_Modes`) |
| `src/Theme.cs` | Motyw ciemny i jasny, wygląd menu |
| `src/Controls.cs` | Kontrolki w kolorach motywu (przyciski, listy, karty) |
| `src/Dialogs.cs` | Okna dialogowe i potwierdzanie zmiany trybu |
| `src/Settings.cs` | Ustawienia i autostart |
| `src/Native.cs` | Deklaracje WinAPI |
| `build.ps1` | Generuje ikonę i kompiluje aplikację |

Ustawienia są zapisane w `HKCU\Software\ResolutionTray`. Autostart to wartość w `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.

## Odinstalowanie

1. Jeśli dodałeś własne rozdzielczości, usuń je w zakładce **Własne rozdzielczości** i kliknij **Zapisz w sterowniku**.
2. Wyłącz w menu **Uruchamiaj razem z Windows**.
3. Zamknij aplikację (**Zamknij** w menu).
4. Usuń plik `.exe`.
5. Opcjonalnie usuń klucz rejestru `HKCU\Software\ResolutionTray`.
