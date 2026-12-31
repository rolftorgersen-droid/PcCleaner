using System.IO;
using System.Text.Json;

namespace PcCleaner.Core.Storage;

/// <summary>Programinställningar, sparas i %LocalAppData%\PcCleaner\settings.json.</summary>
public sealed class AppSettings
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private static string FilePath => Path.Combine(AppInfo.DataFolder, "settings.json");

    public static AppSettings Current { get; } = Load();

    /// <summary>Språk: "sv", "en" eller tomt = samma som Windows (se L.cs).</summary>
    public string Language { get; set; } = "";

    /// <summary>Leta efter nya versioner vid start och var tolfte timme.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Version som användaren valt att hoppa över.</summary>
    public string SkippedVersion { get; set; } = "";

    /// <summary>Vilka rensningskategorier som var valda senast (namn → vald).</summary>
    public Dictionary<string, bool> CategorySelection { get; set; } = [];

    /// <summary>Varna innan cache rensas när webbläsaren eller programmet är igång.</summary>
    public bool WarnWhenProgramsRunning { get; set; } = true;

    /// <summary>Skapa en återställningspunkt före systemrensning och avinstallation (kräver administratör).</summary>
    public bool CreateRestorePoint { get; set; } = true;

    /// <summary>Leta efter rester efter en avinstallation.</summary>
    public bool ScanForLeftovers { get; set; } = true;

    /// <summary>När den automatiska veckorensningen senast kördes.</summary>
    public DateTime? LastAutoClean { get; set; }

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"Inställningarna kunde inte läsas, standardvärden används: {ex.Message}");
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch (Exception ex)
        {
            Log.Warning($"Inställningarna kunde inte sparas: {ex.Message}");
        }
    }
}
