using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using PcCleaner.Core;
using PcCleaner.Core.Cleaning;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Sidan där skräpfiler analyseras och rensas.</summary>
public sealed class CleanerViewModel : ObservableObject
{
    private bool _isBusy;
    private string _summaryText = "Klicka på Analysera för att se hur mycket som kan rensas.";
    private string _driveText = "";
    private double _driveUsedPercent;

    public CleanerViewModel()
    {
        IsAdmin = AdminHelper.IsRunningAsAdmin;

        foreach (var target in CleanTargets.CreateDefault().Where(t => t.IsAvailable))
        {
            var category = new CleanCategoryViewModel(target, IsAdmin);
            category.PropertyChanged += OnCategoryChanged;
            Categories.Add(category);
        }

        AnalyzeCommand = new AsyncRelayCommand(AnalyzeAsync, () => !IsBusy);
        CleanCommand = new AsyncRelayCommand(CleanAsync, () => !IsBusy && SelectedToClean.Any());
        RestartAsAdminCommand = new RelayCommand(() => AdminHelper.RestartAsAdmin());

        UpdateDriveInfo();
    }

    public string Title => "Rensning";

    public ObservableCollection<CleanCategoryViewModel> Categories { get; } = [];

    public AsyncRelayCommand AnalyzeCommand { get; }

    public AsyncRelayCommand CleanCommand { get; }

    public RelayCommand RestartAsAdminCommand { get; }

    public bool IsAdmin { get; }

    public bool ShowAdminBanner => !IsAdmin && Categories.Any(c => c.Target.RequiresAdmin);

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    public string DriveText
    {
        get => _driveText;
        private set => SetProperty(ref _driveText, value);
    }

    public double DriveUsedPercent
    {
        get => _driveUsedPercent;
        private set => SetProperty(ref _driveUsedPercent, value);
    }

    private IEnumerable<CleanCategoryViewModel> SelectedToClean =>
        Categories.Where(c => c.IsSelected && c.HasSomethingToClean);

    private async Task AnalyzeAsync()
    {
        IsBusy = true;
        SummaryText = "Analyserar…";
        try
        {
            foreach (var category in Categories.Where(c => c.IsEnabled))
            {
                category.BeginScan();
                var result = await Task.Run(category.Target.Scan);
                category.SetScanResult(result);
            }

            UpdateSelectionSummary();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task CleanAsync()
    {
        var toClean = SelectedToClean.ToList();
        long total = toClean.Sum(c => c.FoundBytes);

        var answer = MessageBox.Show(
            $"{ByteSize.Format(total)} kommer att tas bort permanent och kan inte återställas.\n\nVill du fortsätta?",
            "Rensa",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        IsBusy = true;
        SummaryText = "Rensar…";
        long freed = 0;
        int skipped = 0;
        try
        {
            foreach (var category in toClean)
            {
                category.BeginClean();
                var result = await Task.Run(category.Target.Clean);
                category.SetCleanResult(result);
                freed += result.BytesFreed;
                skipped += result.FilesSkipped;
            }
        }
        finally
        {
            IsBusy = false;
            UpdateDriveInfo();
        }

        SummaryText = skipped > 0
            ? $"Klart! {ByteSize.Format(freed)} frigjordes. {skipped:N0} filer används av andra program och sparades."
            : $"Klart! {ByteSize.Format(freed)} frigjordes.";
    }

    private void OnCategoryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CleanCategoryViewModel.IsSelected) && !IsBusy &&
            Categories.Any(c => c.State == CategoryState.Scanned))
        {
            UpdateSelectionSummary();
        }
    }

    private void UpdateSelectionSummary()
    {
        long total = SelectedToClean.Sum(c => c.FoundBytes);
        SummaryText = total > 0
            ? $"{ByteSize.Format(total)} kan rensas bland de valda kategorierna."
            : "Det finns inget att rensa bland de valda kategorierna.";
    }

    private void UpdateDriveInfo()
    {
        try
        {
            string? root = Path.GetPathRoot(Environment.SystemDirectory);
            if (root is null)
            {
                return;
            }

            var drive = new DriveInfo(root);
            if (!drive.IsReady || drive.TotalSize <= 0)
            {
                return;
            }

            string label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Lokal disk" : drive.VolumeLabel;
            DriveText = $"{label} ({root.TrimEnd('\\')}) – {ByteSize.Format(drive.AvailableFreeSpace)} ledigt av {ByteSize.Format(drive.TotalSize)}";
            DriveUsedPercent = 100.0 * (drive.TotalSize - drive.TotalFreeSpace) / drive.TotalSize;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DriveText = "";
        }
    }
}
