# Lista zmian

[English](CHANGELOG.md) | **Polski**

Wszystkie ważniejsze zmiany w Rid's Resolution Tray. Pliki do pobrania są na stronie [wydań (Releases)](https://github.com/rideee/ResolutionTray/releases).

Format jest zgodny z [Keep a Changelog](https://keepachangelog.com/pl/1.1.0/), a numeracja wersji z [wersjonowaniem semantycznym](https://semver.org/lang/pl/).

## Plany

Pomysły na kolejne wersje. Nic z tej listy nie jest obiecane, a kolejność może się zmienić. Propozycje mile widziane w [Issues](https://github.com/rideee/ResolutionTray/issues).

### Zaplanowane

- **Własne rozdzielczości na kartach AMD** (eksperymentalnie) - przez listę dodatkowych trybów skalowanych w rejestrze sterownika, z tą samą kopią zapasową i cofaniem co na NVIDIA. Potrzebni testerzy z kartami AMD.
- **Powiadomienia o aktualizacjach** - aplikacja sprawdza na GitHubie, czy jest nowe wydanie, i proponuje instalację.
- **Ulubione osobno dla każdego monitora** - oddzielne listy ulubionych dla każdego podłączonego ekranu.

### Pomysły

- Własne rozdzielczości na grafice Intel (przez Intel Graphics Control Library).
- Profile: automatyczna zmiana rozdzielczości po uruchomieniu wybranej gry lub programu i powrót po jej zamknięciu.
- Włączanie i wyłączanie HDR z menu w trayu i skrótem.
- Podpis cyfrowy, żeby Windows SmartScreen nie ostrzegał przy pierwszym uruchomieniu.
- Instalacja przez `winget`.

## [Niewydane]

### Dodane

- Ta lista zmian z planami, podlinkowana w README i na ekranie Info.

### Zmienione

- Ekran Info opisuje aplikację jako menedżer ekranów zamiast „małej aplikacji w trayu”.

## [2.3.0] - 2026-12-01

Pierwsze wydanie z gotowym plikiem `.exe` - [pobierz](https://github.com/rideee/ResolutionTray/releases/tag/v2.3.0).

### Dodane

- **Nakładka z ulubionymi**: globalny skrót (domyślnie **Win + `**, do zmiany) pokazuje ulubione rozdzielczości jako kafelki na środku ekranu, zawsze na wierzchu. Każdy kafelek podaje rozdzielczość, proporcje, megapiksele i liczbę pikseli. Wybór myszą, strzałkami, Tab / Shift+Tab, Enterem albo numerem kafelka (1-9). Esc albo kliknięcie obok zamyka nakładkę.
- Ustawienie skrótu nakładki w sekcji Skróty klawiszowe, pozycja nakładki w menu w trayu i skrót nakładki w eksporcie konfiguracji.
- **`install.ps1`**: instalacja najnowszego wydania jedną komendą (sprawdzenie sumy kontrolnej, skrót w menu Start, autostart), aktualizacja tą samą komendą i `-Uninstall`.
- Zrzuty ekranu w README.

### Zmienione

- Funkcje dostępne tylko na kartach NVIDIA są wyraźnie oznaczone (plakietka w menu bocznym, na ekranie Własne rozdzielczości, w Sprzęcie, Pomocy i README).
- Strzałki w podpowiedziach są rysowane wektorowo (znak `↑` bywał zastępowany kolorowym emoji).
- README przepisane pod aktualną wersję, z sekcjami Pobieranie i instalacja oraz Wymagania.

### Naprawione

- Glicze graficzne przy zmianie rozmiaru okna głównego. Okno rysuje się teraz do jednego bufora, a listy i panele odrysowują się w całości przy zmianie rozmiaru.
- Awaria przy zamykaniu nakładki (nieskończona rekurencja przy zwalnianiu okien nakładki).

## [2.2.0] - 2026-12-01

### Dodane

- **Globalne skróty klawiszowe** przypisane do konkretnej rozdzielczości i odświeżania, z ekranem do zarządzania nimi, wykrywaniem kolizji („zajęty przez inny program”) i przypisaniem Ctrl + Alt + 1…9 do ulubionych jednym kliknięciem.
- Ekran **Sprzęt**: szczegóły monitora z EDID (producent, model, numer seryjny, data produkcji, rozmiar, wersja EDID), karty graficznej (wersja i data sterownika, VRAM, identyfikator PCI) i wersja Windows, z kopiowaniem do schowka.
- **Eksport i import konfiguracji** do pliku JSON (ustawienia, ulubione, skróty, własne rozdzielczości, autostart).

### Zmienione

- Nowa nazwa wyświetlana: **Rid's Resolution Tray**. Plik `.exe`, klucze rejestru i repozytorium zachowują nazwę `ResolutionTray`.

## [2.1.0] - 2026-12-01

### Dodane

- **Ulubione**: serduszka na liście rozdzielczości. Gdy są ulubione, menu w trayu pokazuje tylko je i natywną rozdzielczość (reszta w podmenu „Wszystkie rozdzielczości”).
- **Menu boczne** w oknie głównym z ekranami Monitory, Własne rozdzielczości, Opcje, Info i Pomoc.
- Ekran **Opcje**: motyw, język, natywny sygnał, skalowanie, potwierdzanie i czas na potwierdzenie (10 / 15 / 30 s), ulubione w trayu, autostart.
- **Angielska** wersja całej aplikacji. Język dopasowuje się do Windows (polski na polskim Windows, w innym wypadku angielski) albo można go wybrać w Opcjach.

## [2.0.0] - 2026-12-01

### Dodane

- **Okno główne** (dwuklik na ikonę w trayu): wykryte monitory z nazwami z EDID, złączem, dokładnym odświeżaniem i skalowaniem, lista rozdzielczości z proporcjami i wyborem odświeżania.
- **Ciemny motyw** (domyślny), a także jasny i systemowy, w oknie, oknach dialogowych i menu w trayu.
- **Własne rozdzielczości na kartach NVIDIA** przez listę `NV_Modes` sterownika, zapisywane z uprawnieniami administratora, z kopią zapasową i opcjonalnym restartem sterownika.
- **Zawsze natywny sygnał**: monitor zostaje w natywnym trybie (np. 5120×1440 @ 240 Hz), a zmienia się tylko rozdzielczość pulpitu, ze skalowaniem na GPU przez `SetDisplayConfig`. Każda rozdzielczość działa z pełnym odświeżaniem. Sposoby skalowania: z zachowaniem proporcji, rozciągnięty, wyśrodkowany.
- Okno potwierdzenia przywraca pełną poprzednią konfigurację ekranów.

### Zmienione

- Przy autostarcie aplikacja uruchamia się od razu w trayu, bez otwierania okna.

## [1.0.0] - 2026-12-01

### Dodane

- Aplikacja w trayu z menu wszystkich rozdzielczości i częstotliwości odświeżania, które zgłasza sterownik.
- Potwierdzenie „Zachować te ustawienia ekranu?”, które po 15 sekundach przywraca poprzedni tryb.
- Start razem z Windows, jedna kopia programu, obsługa kilku monitorów.
- README po angielsku i po polsku.

[Niewydane]: https://github.com/rideee/ResolutionTray/compare/v2.3.0...HEAD
[2.3.0]: https://github.com/rideee/ResolutionTray/releases/tag/v2.3.0
[2.2.0]: https://github.com/rideee/ResolutionTray/commit/3c18020
[2.1.0]: https://github.com/rideee/ResolutionTray/commit/a67acfb
[2.0.0]: https://github.com/rideee/ResolutionTray/commit/efe422a
[1.0.0]: https://github.com/rideee/ResolutionTray/commit/70c1879
