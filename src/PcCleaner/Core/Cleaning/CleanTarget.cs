namespace PcCleaner.Core.Cleaning;

/// <summary>Vad en analys hittade.</summary>
public sealed record ScanResult(long Bytes, int Files);

/// <summary>Vad en rensning gjorde. Överhoppade filer används oftast av ett annat program.</summary>
public sealed record CleanResult(long BytesFreed, int FilesDeleted, int FilesSkipped);

/// <summary>En kategori av skräp som kan analyseras och rensas, t.ex. temporära filer.</summary>
public abstract class CleanTarget
{
    protected CleanTarget(string name, string description, bool requiresAdmin, bool selectedByDefault)
    {
        Name = name;
        Description = description;
        RequiresAdmin = requiresAdmin;
        SelectedByDefault = selectedByDefault;
    }

    public string Name { get; }

    public string Description { get; }

    /// <summary>Kategorin rör systemmappar och kan bara rensas med administratörsbehörighet.</summary>
    public bool RequiresAdmin { get; }

    public bool SelectedByDefault { get; }

    /// <summary>False om kategorin inte finns på datorn, t.ex. en webbläsare som inte är installerad.</summary>
    public virtual bool IsAvailable => true;

    /// <summary>Räknar ut hur mycket som kan tas bort, utan att ändra något.</summary>
    public abstract ScanResult Scan();

    /// <summary>Tar bort filerna. Filer som är låsta hoppas över.</summary>
    public abstract CleanResult Clean();
}
