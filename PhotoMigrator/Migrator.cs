using System.Text;

namespace PhotoMigrator;

public record MediaItem(string FullPath, string Name, string Directory, long Size)
{
    public DateTime Date { get; set; }
    public bool IsLivePhotoPair { get; set; }

    public bool IsImage => Name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                          Name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                          Name.EndsWith(".heic", StringComparison.OrdinalIgnoreCase) ||
                          Name.EndsWith(".heif", StringComparison.OrdinalIgnoreCase) ||
                          Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                          Name.EndsWith(".tiff", StringComparison.OrdinalIgnoreCase) ||
                          Name.EndsWith(".dng", StringComparison.OrdinalIgnoreCase);

    public bool IsVideo => Name.EndsWith(".mov", StringComparison.OrdinalIgnoreCase) ||
                          Name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
                          Name.EndsWith(".m4v", StringComparison.OrdinalIgnoreCase) ||
                          Name.EndsWith(".avi", StringComparison.OrdinalIgnoreCase);
}

public static class Migrator
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".heic", ".heif", ".png", ".gif", ".tiff", ".tif",
        ".mov", ".mp4", ".m4v", ".dng", ".raw", ".avi", ".3gp"
    };

    public static void Run(AppConfig config)
    {
        if (!Directory.Exists(config.SourcePath))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"BŁĄD: Katalog źródłowy nie istnieje: {config.SourcePath}");
            Console.ResetColor();
            return;
        }

        Console.WriteLine("Skanowanie katalogu źródłowego...");
        var allFiles = Directory.EnumerateFiles(config.SourcePath, "*.*", SearchOption.AllDirectories)
            .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)))
            .ToList();

        Console.WriteLine($"Znaleziono łącznie plików multimedialnych: {allFiles.Count}");
        if (allFiles.Count == 0)
        {
            Console.WriteLine("Brak plików do migracji.");
            return;
        }

        Console.WriteLine("Odczytywanie metadanych EXIF / QuickTime...");
        var mediaItemsArray = new MediaItem[allFiles.Count];
        int readCount = 0;
        Parallel.For(0, allFiles.Count, i =>
        {
            var filePath = allFiles[i];
            var fi = new FileInfo(filePath);
            var date = MetadataHelper.GetOriginalDate(filePath);
            mediaItemsArray[i] = new MediaItem(filePath, fi.Name, fi.DirectoryName ?? "", fi.Length) { Date = date };

            int current = Interlocked.Increment(ref readCount);
            if (current % 250 == 0 || current == allFiles.Count)
            {
                Console.Write($"\rOdczyt metadanych: [{current * 100 / allFiles.Count,3}%] ({current}/{allFiles.Count})   ");
            }
        });
        Console.WriteLine();

        var mediaItems = mediaItemsArray.ToList();

        // Parowanie Live Photos: film z pary (o tej samej nazwie i w tym samym folderze) otrzymuje datę zdjęcia
        var photoLookup = mediaItems
            .Where(m => m.IsImage)
            .GroupBy(m => Path.Combine(m.Directory, Path.GetFileNameWithoutExtension(m.Name)).ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var item in mediaItems.Where(m => m.IsVideo))
        {
            var key = Path.Combine(item.Directory, Path.GetFileNameWithoutExtension(item.Name)).ToLowerInvariant();
            if (photoLookup.TryGetValue(key, out var pairedPhoto))
            {
                item.Date = pairedPhoto.Date;
                item.IsLivePhotoPair = true;
            }
        }

        // Filtrowanie po zakresie dat
        var itemsToProcess = mediaItems.Where(item =>
        {
            if (config.StartDate.HasValue && item.Date.Date < config.StartDate.Value.Date) return false;
            if (config.EndDate.HasValue && item.Date.Date > config.EndDate.Value.Date) return false;
            return true;
        }).ToList();

        int filteredOutCount = mediaItems.Count - itemsToProcess.Count;
        if (filteredOutCount > 0)
        {
            Console.WriteLine($"Pominięto plików spoza zakresu dat ({config.StartDate:yyyy-MM-dd} - {config.EndDate:yyyy-MM-dd}): {filteredOutCount}");
        }

        Console.WriteLine($"Pliki do przetworzenia w tej sesji: {itemsToProcess.Count}");
        Console.WriteLine();

        // Kopiowanie do struktury YYYY/YYYY-MM
        int copied = 0;
        int duplicatesSkipped = 0;
        int renamedConflicts = 0;
        int errors = 0;
        long totalBytesCopied = 0;
        var reportLines = new List<string>();

        for (int i = 0; i < itemsToProcess.Count; i++)
        {
            var item = itemsToProcess[i];
            int progress = (int)((i + 1) * 100.0 / itemsToProcess.Count);

            string yearFolder = item.Date.ToString("yyyy");
            string monthFolder = item.Date.ToString("yyyy-MM");
            string destDir = Path.Combine(config.DestinationPath, yearFolder, monthFolder);
            string destFile = Path.Combine(destDir, item.Name);

            try
            {
                if (!Directory.Exists(destDir) && !config.DryRun)
                {
                    Directory.CreateDirectory(destDir);
                }

                if (File.Exists(destFile))
                {
                    var destFi = new FileInfo(destFile);
                    if (destFi.Length == item.Size && MetadataHelper.AreFilesIdentical(item.FullPath, destFile))
                    {
                        duplicatesSkipped++;
                        PrintProgress(progress, i + 1, itemsToProcess.Count, item.Name, "[DUPLIKAT - POMINIĘTO]");
                        reportLines.Add($"| `{item.Name}` | {item.Date:yyyy-MM-dd} | Pominięto (identyczny duplikat w `{yearFolder}/{monthFolder}`) |");
                        continue;
                    }

                    // Konflikt nazwy -> IMG_1234_1.JPG
                    string nameWithoutExt = Path.GetFileNameWithoutExtension(item.Name);
                    string ext = Path.GetExtension(item.Name);
                    int counter = 1;
                    do
                    {
                        destFile = Path.Combine(destDir, $"{nameWithoutExt}_{counter}{ext}");
                        counter++;
                    } while (File.Exists(destFile));

                    renamedConflicts++;
                }

                if (!config.DryRun)
                {
                    File.Copy(item.FullPath, destFile, overwrite: false);

                    if (config.VerifyChecksums)
                    {
                        string srcHash = MetadataHelper.GetSha256(item.FullPath);
                        string dstHash = MetadataHelper.GetSha256(destFile);
                        if (srcHash != dstHash)
                        {
                            File.Delete(destFile);
                            throw new IOException("Niezgodność sumy kontrolnej SHA-256!");
                        }
                    }

                    File.SetLastWriteTime(destFile, item.Date);
                    File.SetCreationTime(destFile, item.Date);
                }

                copied++;
                totalBytesCopied += item.Size;
                string statusText = config.DryRun ? "[DRY-RUN]" : (destFile.EndsWith(item.Name) ? "[SKOPIOWANO]" : "[ZMIENIONO NAZWĘ]");
                PrintProgress(progress, i + 1, itemsToProcess.Count, Path.GetFileName(destFile), statusText);
                reportLines.Add($"| `{item.Name}` | {item.Date:yyyy-MM-dd} | Skopiowano -> `{yearFolder}/{monthFolder}/{Path.GetFileName(destFile)}` |");
            }
            catch (Exception ex)
            {
                errors++;
                PrintProgress(progress, i + 1, itemsToProcess.Count, item.Name, $"[BŁĄD: {ex.Message}]");
                reportLines.Add($"| `{item.Name}` | {item.Date:yyyy-MM-dd} | BŁĄD: {ex.Message} |");
            }
        }

        Console.WriteLine();
        Console.WriteLine();
        PrintSummary(allFiles.Count, filteredOutCount, copied, totalBytesCopied, duplicatesSkipped, renamedConflicts, errors);
        SaveReport(config, itemsToProcess.Count, copied, duplicatesSkipped, renamedConflicts, errors, reportLines);
    }

    private static void PrintProgress(int percent, int current, int total, string fileName, string status)
    {
        string truncatedName = fileName.Length > 28 ? fileName[..25] + "..." : fileName.PadRight(28);
        Console.Write($"\rPostęp: [{percent,3}%] ({current}/{total}) {truncatedName} {status,-26}");
    }

    private static void PrintSummary(int totalScanned, int filteredOut, int copied, long bytes, int duplicates, int renamed, int errors)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("===============================================================================");
        Console.WriteLine("                        PODSUMOWANIE MIGRACJI                                  ");
        Console.WriteLine("===============================================================================");
        Console.ResetColor();
        Console.WriteLine($" -> Wszystkich przeskanowanych:      {totalScanned}");
        Console.WriteLine($" -> Pominięto poza zakresem dat:     {filteredOut}");
        Console.WriteLine($" -> Skopiowano pomyślnie:            {copied} ({(bytes / (1024.0 * 1024.0)):F2} MB)");
        Console.WriteLine($" -> Pominięto duplikatów:            {duplicates}");
        Console.WriteLine($" -> Rozwiązano konfliktów nazw:      {renamed}");
        Console.WriteLine($" -> Błędy:                           {errors}");
        Console.WriteLine("===============================================================================");
    }

    private static void SaveReport(AppConfig config, int total, int copied, int duplicates, int renamed, int errors, List<string> lines)
    {
        string reportFileName = $"Raport_Migracji_{DateTime.Now:yyyyMMdd_HHmmss}.md";
        var report = new StringBuilder();
        report.AppendLine($"# Raport z migracji zdjęć i wideo - {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine();
        report.AppendLine($"- **Katalog źródłowy:** `{config.SourcePath}`");
        report.AppendLine($"- **Katalog docelowy:** `{config.DestinationPath}`");
        report.AppendLine($"- **Zakres dat:** {(config.StartDate.HasValue ? config.StartDate.Value.ToString("yyyy-MM-dd") : "Brak")} - {(config.EndDate.HasValue ? config.EndDate.Value.ToString("yyyy-MM-dd") : "Brak")}");
        report.AppendLine($"- **Tryb:** {(config.DryRun ? "Dry Run (testowy)" : "Rzeczywiste kopiowanie")}");
        report.AppendLine($"- **Liczba przetworzonych plików:** {total}");
        report.AppendLine($"- **Skopiowano:** {copied}");
        report.AppendLine($"- **Pominięte duplikaty:** {duplicates}");
        report.AppendLine($"- **Zmienione nazwy przy konfliktach:** {renamed}");
        report.AppendLine($"- **Błędy:** {errors}");
        report.AppendLine();
        report.AppendLine("## Szczegóły plików");
        report.AppendLine();
        report.AppendLine("| Nazwa pliku | Data wykonania | Status |");
        report.AppendLine("|---|---|---|");
        foreach (var line in lines) report.AppendLine(line);

        File.WriteAllText(reportFileName, report.ToString(), Encoding.UTF8);
        Console.WriteLine($"Szczegółowy raport zapisano w: {Path.GetFullPath(reportFileName)}");
        Console.WriteLine();
    }
}
