using System.IO;
using System.Text.Json;

namespace PcCleaner.Core.Storage;

/// <summary>En genomförd rensning.</summary>
/// <param name="Automatic">Gjord av den automatiska veckorensningen.</param>
public sealed record CleanRecord(DateTime Date, long BytesFreed, int FilesDeleted, bool Automatic = false);

/// <summary>Historik över rensningar, sparas i %LocalAppData%\PcCleaner\historik.json.</summary>
public static class CleanHistory
{
    private const int MaxRecords = 500;

    private static readonly object Gate = new();
    private static List<CleanRecord>? _records;

    private static string FilePath => Path.Combine(AppInfo.DataFolder, "historik.json");

    public static IReadOnlyList<CleanRecord> Records
    {
        get
        {
            lock (Gate)
            {
                return Load().ToList();
            }
        }
    }

    public static long TotalFreed => Records.Sum(r => r.BytesFreed);

    public static void Add(CleanRecord record)
    {
        lock (Gate)
        {
            var records = Load();
            records.Add(record);
            if (records.Count > MaxRecords)
            {
                records.RemoveRange(0, records.Count - MaxRecords);
            }

            Save(records);
        }
    }

    public static void Clear()
    {
        lock (Gate)
        {
            _records = [];
            Save(_records);
        }
    }

    /// <summary>T.ex. "Totalt frigjort: 12,4 GB vid 8 rensningar · senast 2026-11-06".</summary>
    public static string SummaryText
    {
        get
        {
            var records = Records;
            if (records.Count == 0)
            {
                return L.T("Ingen rensning har gjorts ännu.", "No cleaning has been done yet.");
            }

            string times = records.Count == 1 ? L.T("1 rensning", "1 cleaning") : L.T($"{records.Count} rensningar", $"{records.Count} cleanings");
            return L.T($"Totalt frigjort: {ByteSize.Format(records.Sum(r => r.BytesFreed))} vid {times} · senast {records[^1].Date:yyyy-MM-dd HH:mm}", $"Total freed: {ByteSize.Format(records.Sum(r => r.BytesFreed))} in {times} · latest {records[^1].Date:yyyy-MM-dd HH:mm}");
        }
    }

    private static List<CleanRecord> Load()
    {
        if (_records is not null)
        {
            return _records;
        }

        try
        {
            _records = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<List<CleanRecord>>(File.ReadAllText(FilePath)) ?? []
                : [];
        }
        catch (Exception ex)
        {
            Log.Warning($"Historiken kunde inte läsas: {ex.Message}");
            _records = [];
        }

        return _records;
    }

    private static void Save(List<CleanRecord> records)
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(records));
        }
        catch (Exception ex)
        {
            Log.Warning($"Historiken kunde inte sparas: {ex.Message}");
        }
    }
}
