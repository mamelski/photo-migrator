using System.Text;
using PhotoMigrator;

Console.OutputEncoding = Encoding.UTF8;

Console.ForegroundColor = ConsoleColor.Cyan;
Console.WriteLine("===============================================================================");
Console.WriteLine("      PhotoMigrator - Migracja zdjęć i wideo z iCloud do OneDrive              ");
Console.WriteLine("                Sortowanie według roku i miesiąca (YYYY/YYYY-MM)               ");
Console.WriteLine("===============================================================================");
Console.ResetColor();
Console.WriteLine();

// 1. Wczytanie konfiguracji z pliku config.json lub argumentów wiersza poleceń
var config = AppConfig.Load(args);

Console.WriteLine("Konfiguracja:");
Console.WriteLine($" -> Źródło:        {config.SourcePath}");
Console.WriteLine($" -> Cel:           {config.DestinationPath}");
Console.WriteLine($" -> Zakres dat:    {(config.StartDate.HasValue ? config.StartDate.Value.ToString("yyyy-MM-dd") : "Brak (od początku)")} do {(config.EndDate.HasValue ? config.EndDate.Value.ToString("yyyy-MM-dd") : "Brak (do końca)")}");
Console.WriteLine($" -> Tryb:          {(config.DryRun ? "Testowy (Dry Run - bez kopiowania)" : "Kopiowanie plików")}");
Console.WriteLine($" -> Sumy SHA-256:  {(config.VerifyChecksums ? "Weryfikacja włączona" : "Wyłączona")}");
Console.WriteLine();

// 2. Uruchomienie migracji
Migrator.Run(config);
