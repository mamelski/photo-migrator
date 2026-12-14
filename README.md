# PhotoMigrator

Proste i niezawodne narzędzie konsolowe w C# (.NET 10) do migracji biblioteki zdjęć i filmów z **iCloud Photos** do **OneDrive** (lub dowolnego innego dysku/folderu) z automatycznym podziałem na katalogi `YYYY/YYYY-MM/` według daty wykonania.

Zero zewnętrznych bibliotek (brak pakietów NuGet) – prosty, czytelny kod w C# podzielony na 4 zwięzłe moduły (`Program.cs`, `AppConfig.cs`, `Migrator.cs`, `MetadataHelper.cs`).

---

## Główne możliwości

- **Sortowanie według daty wykonania (`YYYY/YYYY-MM/`)**:
  - Zdjęcia (JPEG, HEIC, PNG, TIFF): odczyt tagów EXIF `DateTimeOriginal`.
  - Wideo (MOV, MP4, M4V): odczyt atomów QuickTime (`mvhd` / `mdhd` creation time).
  - Fallback: wykrywanie daty z nazwy pliku lub dat systemu plików.
- **Wsparcie dla Apple Live Photos**:
  - Automatyczne parowanie zdjęć (`.HEIC`/`.JPG`) z filmami (`.MOV`) i umieszczanie ich w tym samym podfolderze z tą samą datą.
- **Filtrowanie zakresu dat (`startDate`, `endDate`)**:
  - Możliwość migracji tylko wybranego okresu (np. pojedynczego roku lub miesięcy).
- **Bezpieczeństwo i deduplikacja**:
  - Wykrywanie identycznych plików (rozmiar + SHA-256) i pomijanie duplikatów.
  - Automatyczna zmiana nazwy przy kolizjach różnych plików o tej samej nazwie.
  - Opcjonalna weryfikacja sumy kontrolnej SHA-256 po zapisie.
  - Tryb symulacji (`dryRun`) bez dotykania plików na dysku.

---

## Konfiguracja (`config.json`)

Lokalny plik `config.json` jest domyślnie dodany do `.gitignore`, dzięki czemu Twoje prywatne ścieżki nie trafią do repozytorium.

Przy pierwszym uruchomieniu plik `config.json` tworzy się automatycznie. Możesz go również utworzyć na podstawie `config.example.json`:

```json
{
  "sourcePath": "C:\\Users\\TwojaNazwa\\Pictures\\iCloud Photos\\Photos",
  "destinationPath": "C:\\Users\\TwojaNazwa\\OneDrive\\Photos\\iCloud",
  "startDate": "2024-01-01",
  "endDate": "2024-12-31",
  "dryRun": false,
  "verifyChecksums": true
}
```

- `sourcePath` – ścieżka do katalogu pobranych zdjęć z iCloud
- `destinationPath` – ścieżka docelowa w OneDrive
- `startDate` / `endDate` – opcjonalny filtr dat (format `YYYY-MM-DD` lub `null`, aby migrować wszystko)
- `dryRun` – `true` dla bezpiecznego testu na sucho (bez kopiowania)
- `verifyChecksums` – `true` dla sprawdzania sum SHA-256 po skopiowaniu

---

## Uruchomienie

Wystarczy wpisać:

```powershell
dotnet run --project PhotoMigrator
```

Opcjonalnie możesz nadpisać ustawienia parametrami:
```powershell
dotnet run --project PhotoMigrator -- --dry-run
dotnet run --project PhotoMigrator -- --start 2024-01-01 --end 2024-12-31
```
