using System.Diagnostics;

namespace PcCleaner.Core.Cleaning;

/// <summary>
/// Vad en analys hittade. <paramref name="SizeUnknown"/> betyder att storleken bara kan mätas genom att rensa.
/// <paramref name="Note"/> är en kort upplysning, t.ex. "Firefox är igång".
/// </summary>
public sealed record ScanResult(long Bytes, int Files, bool SizeUnknown = false, string? Note = null);

/// <summary>Vad en rensning gjorde. Överhoppade filer används oftast av ett annat program.</summary>
public sealed record CleanResult(long BytesFreed, int FilesDeleted, int FilesSkipped, string? Note = null);

/// <summary>En fil som visas under Detaljer.</summary>
public sealed record FileItem(string Path, long Bytes, DateTime Modified);

/// <summary>En kategori av skräp som kan analyseras och rensas, t.ex. temporära filer.</summary>
public abstract class CleanTarget
{
    protected CleanTarget(
        (string Sv, string En) name,
        string description,
        bool requiresAdmin,
        bool selectedByDefault,
        IReadOnlyList<string>? processNames = null)
    {
        Key = name.Sv;
        Name = L.T(name.Sv, name.En);
        Description = description;
        RequiresAdmin = requiresAdmin;
        SelectedByDefault = selectedByDefault;
        ProcessNames = processNames ?? [];
    }

    /// <summary>
    /// Fast nyckel som inte ändras med språket (det svenska namnet). Används för att spara vilka kategorier som
    /// är valda, så att ett eget val finns kvar när språket byts.
    /// </summary>
    public string Key { get; }

    /// <summary>Namnet på det valda språket.</summary>
    public string Name { get; }

    public string Description { get; }

    /// <summary>Kategorin rör systemmappar och kan bara rensas med administratörsbehörighet.</summary>
    public bool RequiresAdmin { get; }

    public bool SelectedByDefault { get; }

    /// <summary>Program (processnamn utan .exe) som bör vara stängda för att rensningen ska bli fullständig.</summary>
    public IReadOnlyList<string> ProcessNames { get; }

    /// <summary>Filerna flyttas till papperskorgen i stället för att tas bort direkt.</summary>
    public virtual bool UsesRecycleBin => false;

    /// <summary>Kryssrutans läge sparas till nästa gång programmet startas.</summary>
    public virtual bool RememberSelection => true;

    /// <summary>Antalet som text, t.ex. "3 filer".</summary>
    public virtual string CountText(int count) => count == 1 ? L.T("1 fil", "1 file") : L.T($"{count:N0} filer", $"{count:N0} files");

    /// <summary>False om kategorin inte finns på datorn, t.ex. en webbläsare som inte är installerad.</summary>
    public virtual bool IsAvailable => true;

    /// <summary>Mapparna som rensas, visas under Detaljer.</summary>
    public virtual IReadOnlyList<string> Locations => [];

    /// <summary>Räknar ut hur mycket som kan tas bort, utan att ändra något.</summary>
    public abstract ScanResult Scan(CancellationToken ct);

    /// <summary>
    /// Tar bort filerna. Filer som är låsta hoppas över. Avbryts rensningen
    /// returneras det som hann göras. <paramref name="progress"/> får antalet behandlade filer.
    /// </summary>
    public abstract CleanResult Clean(IProgress<int>? progress, CancellationToken ct);

    /// <summary>De största filerna som skulle rensas, för Detaljer.</summary>
    public virtual IReadOnlyList<FileItem> LargestFiles(int count, CancellationToken ct) => [];

    /// <summary>Namnen på de program i <see cref="ProcessNames"/> som är igång just nu.</summary>
    public IReadOnlyList<string> RunningProcesses()
    {
        var running = new List<string>();
        foreach (string name in ProcessNames)
        {
            try
            {
                var processes = Process.GetProcessesByName(name);
                if (processes.Length > 0)
                {
                    running.Add(name);
                }

                foreach (var process in processes)
                {
                    process.Dispose();
                }
            }
            catch (Exception)
            {
                // Processlistan gick inte att läsa; strunta i varningen.
            }
        }

        return running;
    }
}
