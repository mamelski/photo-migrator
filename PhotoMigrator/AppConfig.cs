using System.Text.Json;

namespace PhotoMigrator;

public class AppConfig
{
    public string SourcePath { get; set; } = "";
    public string DestinationPath { get; set; } = "";
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool DryRun { get; set; } = false;
    public bool VerifyChecksums { get; set; } = true;

    public static AppConfig Load(string[] args)
    {
        string[] searchPaths = ["config.json", "../config.json", Path.Combine(AppContext.BaseDirectory, "config.json")];
        string? configPath = searchPaths.FirstOrDefault(File.Exists);
        AppConfig? config = null;

        if (configPath != null)
        {
            try
            {
                string json = File.ReadAllText(configPath);
                config = JsonSerializer.Deserialize<AppConfig>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ostrzeżenie: Błąd odczytu {configPath} ({ex.Message}), użyto wartości domyślnych.");
            }
        }

        if (config == null)
        {
            string defaultICloud = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "iCloud Photos", "Photos");
            string defaultOneDrive = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "OneDrive", "Photos", "iCloud");

            config = new AppConfig
            {
                SourcePath = defaultICloud,
                DestinationPath = defaultOneDrive,
                StartDate = null,
                EndDate = null,
                DryRun = false,
                VerifyChecksums = true
            };

            const string targetNewConfig = "config.json";
            if (!File.Exists(targetNewConfig))
            {
                var opt = new JsonSerializerOptions { WriteIndented = true };
                File.WriteAllText(targetNewConfig, JsonSerializer.Serialize(config, opt));
                Console.WriteLine($"Utworzono domyślny plik konfiguracyjny: {Path.GetFullPath(targetNewConfig)}");
            }
        }

        // Opcjonalne nadpisanie argumentami CLI
        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if ((arg is "-s" or "--source") && i + 1 < args.Length) config.SourcePath = args[++i];
            else if ((arg is "-d" or "--dest" or "--destination") && i + 1 < args.Length) config.DestinationPath = args[++i];
            else if (arg is "-n" or "--dry-run") config.DryRun = true;
            else if (arg is "--no-verify") config.VerifyChecksums = false;
            else if ((arg is "--start" or "--start-date") && i + 1 < args.Length && DateTime.TryParse(args[++i], out var sd)) config.StartDate = sd;
            else if ((arg is "--end" or "--end-date") && i + 1 < args.Length && DateTime.TryParse(args[++i], out var ed)) config.EndDate = ed;
        }

        return config;
    }
}
