using PcCleaner.Core;
using PcCleaner.Core.Cleaning;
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

    public CleanCategoryViewModel(CleanTarget target, bool isAdmin)
    {
        Target = target;
        IsEnabled = !target.RequiresAdmin || isAdmin;
        _isSelected = IsEnabled && target.SelectedByDefault;
        _state = IsEnabled ? CategoryState.NotScanned : CategoryState.RequiresAdmin;
    }

    public CleanTarget Target { get; }

    public string Name => Target.Name;

    public string Description => Target.Description;

    public bool IsEnabled { get; }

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

    public bool HasSomethingToClean => State == CategoryState.Scanned && _scan is { Files: > 0 };

    public string StatusText => State switch
    {
        CategoryState.NotScanned => "Inte analyserad",
        CategoryState.Scanning => "Analyserar…",
        CategoryState.Cleaning => "Rensar…",
        CategoryState.RequiresAdmin => "Kräver administratör",
        CategoryState.Scanned when _scan is { Files: > 0 } scan =>
            $"{ByteSize.Format(scan.Bytes)} · {FileCount(scan.Files)}",
        CategoryState.Scanned => "Inget att rensa",
        CategoryState.Cleaned when _clean is { } clean => CleanedText(clean),
        _ => "",
    };

    public void BeginScan() => State = CategoryState.Scanning;

    public void BeginClean() => State = CategoryState.Cleaning;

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

    private static string CleanedText(CleanResult clean)
    {
        string text = clean.FilesDeleted > 0 ? $"Rensat {ByteSize.Format(clean.BytesFreed)}" : "Rensat";
        return clean.FilesSkipped > 0 ? $"{text} · {clean.FilesSkipped} används och sparades" : text;
    }

    private static string FileCount(int files) => files == 1 ? "1 fil" : $"{files:N0} filer";
}
