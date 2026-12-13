---
sessionId: session-261213-143215-5kve
---

# Requirements

### Overview & Goals
Głównym celem jest bezpieczne utworzenie repozytorium Git dla projektu PhotoMigrator, odfiltrowanie plików binarnych i tymczasowych za pomocą pliku `.gitignore`, utworzenie repozytorium na platformie GitHub oraz opublikowanie kodu z zachowaniem czystej historii commitów.

### Scope
- **In Scope**:
  - Konfiguracja pliku `.gitignore` dedykowanego dla .NET 10, C# oraz środowisk Visual Studio / JetBrains Rider.
  - Inicjalizacja lokalnego repozytorium Git w katalogu `C:\repos\photo-migrator`.
  - Utworzenie pliku `README.md` z opisem projektu.
  - Podział zmian na logiczne commity (baza projektu + implementacja migracji).
  - Utworzenie zdalnego repozytorium na koncie GitHub (`mamelski`) za pomocą GitHub CLI (`gh`) i wypchnięcie gałęzi `main`.
- **Out of Scope**:
  - Zmiany w logice biznesowej parserów EXIF/QuickTime i silnika migracji.
  - Wgrywanie do repozytorium wygenerowanych plików binarnych (`bin/`, `obj/`) lub raportów testowych.

### User Stories
- Jako deweloper chcę mieć zainicjalizowane repozytorium Git z poprawnym `.gitignore`, aby nie commitować plików kompilacji i nie zaśmiecać repozytorium.
- Jako deweloper chcę posiadać czytelny commit bazowy oraz commit z funkcjonalnościami, aby zachować przejrzystą historię zmian.
- Jako deweloper chcę utworzyć zdalne repozytorium na GitHubie i wypchnąć kod jednym spójnym procesem.

### Functional Requirements
- Plik `.gitignore` musi skutecznie ignorować foldery `bin/`, `obj/`, pliki `.user`, katalogi `.idea/` oraz pliki Markdown generowane w trakcie testów migracji.
- Projekt powinien być zainicjalizowany w głównym katalogu repozytorium `C:\repos\photo-migrator`.
- Repozytorium na GitHubie powinno być powiązane z gałęzią `main`.

# Technical Design

### Current Implementation
W katalogu `C:\repos\photo-migrator\PhotoMigrator` znajduje się kompletna implementacja aplikacji konsolowej PhotoMigrator w C# (.NET 10), zawierająca:
- Parsery metadanych: `Metadata/ExifParser.cs`, `Metadata/QuickTimeParser.cs`, `Metadata/DateExtractor.cs`.
- Modele i serwisy: `Models/MediaFile.cs`, `Services/MigrationService.cs`, `Services/ChecksumService.cs`, `Services/ReportService.cs`.
- Pliki projektu i rozwiązania: `PhotoMigrator.csproj`, `PhotoMigrator.slnx`, `global.json`.
- Foldery ze zbudowanymi plikami binarnymi: `bin/`, `obj/`.

Katalog nie posiada jeszcze zainicjalizowanego repozytorium Git (`.git`) ani pliku `.gitignore`. Narzędzie GitHub CLI (`gh`) jest zainstalowane i pomyślnie uwierzytelnione na koncie `mamelski`.

### Key Decisions
- **Lokalizacja repozytorium**: Inicjalizacja Git na poziomie `C:\repos\photo-migrator` (poziom nadrzędny wobec `PhotoMigrator/`), co pozwala na trzymanie `.gitignore`, `README.md` oraz ewentualnych przyszłych modułów/dokumentacji w głównym korzeniu.
- **Dwuetapowa historia commitów**:
  1. *Commit 1 (Initial Setup)*: `.gitignore`, `README.md`, `PhotoMigrator.slnx`, `PhotoMigrator.csproj`, `global.json` (czysty szkielet projektu).
  2. *Commit 2 (Implementation)*: Kod źródłowy C# z parserami binarnymi, logiką Live Photos i raportowaniem.
- **Automatyzacja GitHub CLI**: Wykorzystanie polecenia `gh repo create` do utworzenia zdalnego repozytorium bez konieczności ręcznego wyklikiwania w przeglądarce.

### Proposed Changes
1. Utworzenie pliku `.gitignore` w katalogu `C:\repos\photo-migrator` ze standardowymi regułami dla .NET oraz ignorowaniem raportów `Raport_Migracji_*.md`.
2. Utworzenie pliku `README.md` z podsumowaniem możliwości PhotoMigratora (podział na foldery `YYYY/YYYY-MM`, bezbiblioteczne parsowanie EXIF/QuickTime, wsparcie dla Live Photos i detekcja duplikatów).
3. Wykonanie `git init -b main`.
4. Wykonanie stage'owania i commitów w dwóch logicznych krokach.
5. Utworzenie repozytorium na GitHubie (`gh repo create photo-migrator --source=. --remote=origin --push`).

### Architecture Diagram
```mermaid
graph LR
    A[Lokalny folder projektu] --> B[Dodanie .gitignore i README.md]
    B --> C[git init -b main]
    C --> D[Commit 1: Pusty szablon projektu]
    D --> E[Commit 2: Implementacja PhotoMigrator]
    E --> F[gh repo create na GitHubie]
    F --> G[git push origin main]
```

### File Structure
```
C:\repos\photo-migrator\
├── .gitignore                   (nowy)
├── README.md                    (nowy)
└── PhotoMigrator\
    ├── global.json
    ├── PhotoMigrator.csproj
    ├── PhotoMigrator.slnx
    ├── Program.cs
    ├── Metadata\
    │   ├── DateExtractor.cs
    │   ├── ExifParser.cs
    │   └── QuickTimeParser.cs
    ├── Models\
    │   ├── Enums.cs
    │   ├── MediaFile.cs
    │   └── MigrationReport.cs
    └── Services\
        ├── ChecksumService.cs
        ├── MigrationService.cs
        └── ReportService.cs
```

### Risks
- **Przypadkowe zacommitowanie `bin/` i `obj/`**: Rozwiązaniem jest utworzenie i zapisanie pliku `.gitignore` przed wykonaniem jakichkolwiek poleceń `git add`.
- **Konflikt nazw repozytorium na GitHubie**: Sprawdzenie czy repozytorium `photo-migrator` już nie istnieje na koncie użytkownika przed wywołaniem `gh repo create`.

# Delivery Steps

###   Step 1: Konfiguracja .gitignore i inicjalizacja lokalnego repozytorium Git
Lokalne repozytorium Git zostaje zainicjalizowane w katalogu `C:\repos\photo-migrator`, a pliki tymczasowe i kompilacji (`bin/`, `obj/`, `.idea/`) są bezpiecznie ignorowane.

- Utworzenie kompletnego pliku `.gitignore` dla platformy .NET / C# w katalogu nadrzędnym projektu (`C:\repos\photo-migrator`).
- Dodanie reguł wykluczających katalogi `bin/`, `obj/`, cache IDE (`.vs/`, `.idea/`), pliki użytkownika (`*.user`) oraz generowane raporty migracji (`Raport_Migracji_*.md`).
- Zainicjalizowanie repozytorium Git z domyślną gałęzią `main` poleceniem `git init -b main`.
- Przygotowanie czytelnego pliku `README.md` opisującego działanie i przeznaczenie narzędzia PhotoMigrator.

###   Step 2: Utworzenie commitów z zachowaniem czystej historii
Historia repozytorium posiada uporządkowany commit początkowy (struktura projektu) oraz commit z pełną implementacją PhotoMigrator.

- Dodanie plików konfiguracyjnych i struktury projektu (`.gitignore`, `README.md`, `PhotoMigrator/PhotoMigrator.slnx`, `PhotoMigrator/PhotoMigrator.csproj`, `PhotoMigrator/global.json`) do stage'a.
- Wykonanie pierwszego commita: `git commit -m "Initial commit: project structure and configuration"`.
- Dodanie właściwych plików źródłowych aplikacji (`PhotoMigrator/Program.cs`, `PhotoMigrator/Metadata/`, `PhotoMigrator/Models/`, `PhotoMigrator/Services/`).
- Wykonanie commita wdrożeniowego: `git commit -m "Implement native metadata extraction and migration engine"`.
- Weryfikacja czystości drzewa roboczego za pomocą `git status` i `git log`.

###   Step 3: Utworzenie repozytorium na GitHubie i wypchnięcie kodu (git push)
Repozytorium zostaje utworzone na GitHubie pod zalogowanym kontem użytkownika, a kod zostaje opublikowany i zsynchronizowany.

- Utworzenie zdalnego repozytorium na GitHubie przy użyciu narzędzia GitHub CLI (`gh repo create photo-migrator`).
- Skonfigurowanie wskaźnika zdalnego `origin` i powiązanie lokalnej gałęzi `main` ze zdalną.
- Wypchnięcie historii commitów do chmury poleceniem `git push -u origin main`.
- Zweryfikowanie stanu zdalnego repozytorium poleceniem `gh repo view`.