using PcCleaner.Core;
using PcCleaner.Core.Cleaning;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

public enum CategoryState
{
    NotScanned,
    Scanning,
    Scanned,
    Cleaning,
    Cleaned,
    RequiresAdmin,
}

/// <summary>En rad i rensningslistan.</summary>
public sealed class CleanCategoryViewModel : ObservableObject
{
    private bool _isSelected;
    private CategoryState _state;
    private ScanResult? _scan;
    private CleanResult? _clean;
    private int _cleanedSoFar;

    public CleanCategoryViewModel(CleanTarget target, bool isAdmin, bool? savedSelection)
    {
        Target = target;
        IsEnabled = !target.RequiresAdmin || isAdmin;
        _isSelected = IsEnabled && (savedSelection ?? target.SelectedByDefault);
        _state = IsEnabled ? CategoryState.NotScanned : CategoryState.RequiresAdmin;
        DetailsCommand = new AsyncRelayCommand(ShowDetailsAsync, () => !IsWorking);
    }

    public CleanTarget Target { get; }

    public string Name => Target.Name;

    public string Description => Target.Description;

    public bool IsEnabled { get; }

    public AsyncRelayCommand DetailsCommand { get; }

    /// <summary>Visar en liten markering när filerna flyttas till papperskorgen.</summary>
    public bool UsesRecycleBin => Target.UsesRecycleBin;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value && IsEnabled);
    }

    public CategoryState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(IsWorking));
            }
        }
    }

    public bool IsWorking => State is CategoryState.Scanning or CategoryState.Cleaning;

    /// <summary>Det som senaste analysen hittade, eller 0 om den inte är analyserad.</summary>
    public long FoundBytes => State == CategoryState.Scanned ? _scan?.Bytes ?? 0 : 0;

    /// <summary>Antal filer som senaste analysen hittade.</summary>
    public int FoundFiles => State == CategoryState.Scanned ? _scan?.Files ?? 0 : 0;

    public bool SizeUnknown => State == CategoryState.Scanned && _scan is { SizeUnknown: true };

    public bool HasSomethingToClean => State == CategoryState.Scanned && _scan is { Files: > 0 };

    public string StatusText => State switch
    {
        CategoryState.NotScanned => "Inte analyserad",
        CategoryState.Scanning => "Analyserar…",
        CategoryState.Cleaning when _cleanedSoFar > 0 => $"Rensar… {Target.CountText(_cleanedSoFar)}",
        CategoryState.Cleaning => "Rensar…",
        CategoryState.RequiresAdmin => "Kräver administratör",
        CategoryState.Scanned when _scan is { SizeUnknown: true } => "Storleken visas efter rensningen",
        CategoryState.Scanned when Target is CookieTarget && _scan is { } cookies =>
            WithNote(cookies.Files > 0 ? Target.CountText(cookies.Files) : cookies.Note is null ? "Inget att rensa" : "", cookies.Note),
        CategoryState.Scanned when _scan is { Files: > 0 } scan =>
            $"{ByteSize.Format(scan.Bytes)} · {Target.CountText(scan.Files)}",
        CategoryState.Scanned => "Inget att rensa",
        CategoryState.Cleaned when Target is CookieTarget && _clean is { } cookies =>
            WithNote(cookies.FilesDeleted > 0 ? $"Rensat {Target.CountText(cookies.FilesDeleted)}" : "", cookies.Note),
        CategoryState.Cleaned when _clean is { } clean => CleanedText(clean),
        _ => "",
    };

    public void BeginScan() => State = CategoryState.Scanning;

    public void BeginClean()
    {
        _cleanedSoFar = 0;
        State = CategoryState.Cleaning;
    }

    /// <summary>Uppdateras under rensningen med antal behandlade filer.</summary>
    public void ReportCleaned(int files)
    {
        _cleanedSoFar = files;
        OnPropertyChanged(nameof(StatusText));
    }

    /// <summary>Analysen avbröts innan den här kategorin hann bli klar.</summary>
    public void ResetScan()
    {
        _scan = null;
        State = IsEnabled ? CategoryState.NotScanned : CategoryState.RequiresAdmin;
        OnPropertyChanged(nameof(FoundBytes));
    }

    public void SetScanResult(ScanResult result)
    {
        _scan = result;
        State = CategoryState.Scanned;
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(FoundBytes));
    }

    public void SetCleanResult(CleanResult result)
    {
        _clean = result;
        _scan = null;
        State = CategoryState.Cleaned;
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(FoundBytes));
    }

    private async Task ShowDetailsAsync()
    {
        if (Target is CookieTarget cookies)
        {
            var hosts = await Task.Run(cookies.Hosts);
            var running = cookies.RunningProcesses();
            ListWindow.ShowList(
                Name,
                Description + (hosts.Count > 0 ? "\n\nNedan visas webbplatserna vars kakor skulle tas bort." : ""),
                hosts.Select(h => new ListItem(h.Host, h.Browser, Target.CountText((int)Math.Min(h.Count, int.MaxValue)), isChecked: false)).ToList(),
                running.Count > 0
                    ? "Stäng webbläsaren och öppna Detaljer igen för att se kakorna."
                    : "Det finns inget att rensa i den här kategorin just nu.");
            return;
        }

        var locations = await Task.Run(() => Target.Locations);
        var files = await Task.Run(() => Target.LargestFiles(50, CancellationToken.None));

        var items = new List<ListItem>();
        items.AddRange(locations.Select(l => new ListItem(l, "Mapp som rensas", isChecked: false)));
        items.AddRange(files.Select(f => new ListItem(
            System.IO.Path.GetFileName(f.Path),
            f.Path,
            f.Modified == DateTime.MinValue ? ByteSize.Format(f.Bytes) : $"{ByteSize.Format(f.Bytes)} · {f.Modified:yyyy-MM-dd}",
            isChecked: false)));

        string message = Description;
        if (files.Count > 0)
        {
            message += $"\n\nNedan visas mapparna och de {files.Count} största filerna som skulle rensas.";
        }

        if (Target.UsesRecycleBin)
        {
            message += " Filerna flyttas till papperskorgen.";
        }

        ListWindow.ShowList(Name, message, items, "Det finns inget att rensa i den här kategorin just nu.");
    }

    private static string WithNote(string text, string? note) =>
        string.Join(" · ", new[] { text, note }.Where(t => !string.IsNullOrEmpty(t)));

    private string CleanedText(CleanResult clean)
    {
        string text = clean.BytesFreed > 0 ? $"Rensat {ByteSize.Format(clean.BytesFreed)}" : "Rensat";
        return clean.FilesSkipped > 0 ? $"{text} · {Target.CountText(clean.FilesSkipped)} kunde inte tas bort" : text;
    }
}
