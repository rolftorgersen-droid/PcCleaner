using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using PcCleaner.Core;
using PcCleaner.Core.Cleaning;
using PcCleaner.Core.Storage;
using PcCleaner.Core.SystemTools;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Sidan där skräpfiler analyseras och rensas.</summary>
public sealed class CleanerViewModel : ObservableObject
{
    private static readonly Dictionary<string, string> ProcessDisplayNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chrome"] = "Google Chrome",
        ["msedge"] = "Microsoft Edge",
        ["brave"] = "Brave",
        ["firefox"] = "Firefox",
        ["ms-teams"] = "Teams",
        ["Teams"] = "Teams",
        ["discord"] = "Discord",
        ["Spotify"] = "Spotify",
    };

    private bool _isBusy;
    private string _summaryText = L.T("Klicka på Analysera för att se hur mycket som kan rensas.", "Click Analyze to see how much can be cleaned.");
    private string _driveText = "";
    private double _driveUsedPercent;
    private double _progress;
    private string _historyText = CleanHistory.SummaryText;
    private CancellationTokenSource? _cts;

    public CleanerViewModel()
    {
        IsAdmin = AdminHelper.IsRunningAsAdmin;

        var saved = AppSettings.Current.CategorySelection;
        foreach (var target in CleanTargets.CreateDefault().Where(t => t.IsAvailable))
        {
            bool? selection = target.RememberSelection && saved.TryGetValue(target.Key, out bool s) ? s : null;
            var category = new CleanCategoryViewModel(target, IsAdmin, selection);
            category.PropertyChanged += OnCategoryChanged;
            Categories.Add(category);
        }

        AnalyzeCommand = new AsyncRelayCommand(AnalyzeAsync, () => !IsBusy);
        CleanCommand = new AsyncRelayCommand(CleanAsync, () => !IsBusy && SelectedToClean.Any());
        CancelCommand = new RelayCommand(Cancel, () => IsBusy && _cts is { IsCancellationRequested: false });
        RestartAsAdminCommand = new RelayCommand(() => AdminActions.Restart(Pages.Cleaning));

        UpdateDriveInfo();
    }

    public string Title => L.T("Rensning", "Cleanup");

    public ObservableCollection<CleanCategoryViewModel> Categories { get; } = [];

    public AsyncRelayCommand AnalyzeCommand { get; }

    public AsyncRelayCommand CleanCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand RestartAsAdminCommand { get; }

    public bool IsAdmin { get; }

    public bool ShowAdminBanner => !IsAdmin && Categories.Any(c => c.Target.RequiresAdmin);

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    /// <summary>Förlopp 0–100 för pågående analys eller rensning.</summary>
    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    public string HistoryText
    {
        get => _historyText;
        private set => SetProperty(ref _historyText, value);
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

    private void Cancel()
    {
        _cts?.Cancel();
        SummaryText = L.T("Avbryter…", "Cancelling…");
    }

    private async Task AnalyzeAsync()
    {
        IsBusy = true;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        var toScan = Categories.Where(c => c.IsEnabled).ToList();
        Progress = 0;
        try
        {
            for (int i = 0; i < toScan.Count; i++)
            {
                var category = toScan[i];
                SummaryText = L.T($"Analyserar {category.Name}…", $"Analyzing {category.Name}…");
                category.BeginScan();
                try
                {
                    var result = await Task.Run(() => category.Target.Scan(ct), ct);
                    category.SetScanResult(result);
                }
                catch (OperationCanceledException)
                {
                    foreach (var rest in toScan.Skip(i))
                    {
                        rest.ResetScan();
                    }

                    SummaryText = L.T("Analysen avbröts.", "The analysis was cancelled.");
                    return;
                }

                Progress = 100.0 * (i + 1) / toScan.Count;
            }

            UpdateSelectionSummary();
        }
        finally
        {
            IsBusy = false;
            Progress = 0;
            _cts.Dispose();
            _cts = null;
        }
    }

    private async Task CleanAsync()
    {
        var toClean = SelectedToClean.ToList();
        if (!ConfirmClean(toClean))
        {
            return;
        }

        IsBusy = true;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        Progress = 0;

        // Före ändringar i systemet: en återställningspunkt att backa till.
        string restoreText = "";
        if (AppSettings.Current.CreateRestorePoint && IsAdmin && toClean.Any(c => c.Target.RequiresAdmin))
        {
            SummaryText = L.T("Skapar återställningspunkt…", "Creating restore point…");
            var restore = await Task.Run(() => RestorePoint.TryCreate(L.T("PcCleaner – före rensning", "PcCleaner – before cleaning")));
            restoreText = restore.Message;
        }

        long freed = 0;
        int deleted = 0;
        int skipped = 0;
        int cookies = 0;
        var cookieNotes = new List<string>();
        bool cancelled = false;
        try
        {
            long totalFiles = Math.Max(1, toClean.Sum(c => (long)Math.Max(1, c.FoundFiles)));
            long doneFiles = 0;

            foreach (var category in toClean)
            {
                if (ct.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }

                SummaryText = L.T($"Rensar {category.Name}…", $"Cleaning {category.Name}…");
                category.BeginClean();
                long before = doneFiles;
                int expected = Math.Max(1, category.FoundFiles);
                var progress = new Progress<int>(n =>
                {
                    category.ReportCleaned(n);
                    Progress = 100.0 * (before + Math.Min(n, expected)) / totalFiles;
                });

                var result = await Task.Run(() => category.Target.Clean(progress, ct));
                category.SetCleanResult(result);
                freed += result.BytesFreed;
                if (category.Target is CookieTarget)
                {
                    // Kakor är rader i en databas, inte filer; de räknas för sig.
                    cookies += result.FilesDeleted;
                    if (result.Note is { } note)
                    {
                        cookieNotes.Add(note);
                    }
                }
                else
                {
                    deleted += result.FilesDeleted;
                    skipped += result.FilesSkipped;
                }

                doneFiles += expected;
                Progress = 100.0 * doneFiles / totalFiles;
                Log.Info($"Rensade {category.Name}: {ByteSize.Format(result.BytesFreed)}, {category.Target.CountText(result.FilesDeleted)}, {result.FilesSkipped} överhoppade.");
            }

            cancelled |= ct.IsCancellationRequested;
        }
        finally
        {
            IsBusy = false;
            Progress = 0;
            _cts.Dispose();
            _cts = null;
            UpdateDriveInfo();
        }

        if (deleted > 0 || freed > 0)
        {
            CleanHistory.Add(new CleanRecord(DateTime.Now, freed, deleted));
            HistoryText = CleanHistory.SummaryText;
        }

        string skippedText = skipped > 0
            ? L.T($"{skipped:N0} filer används av andra program och sparades.", $"{skipped:N0} files are used by other programs and were kept.")
            : "";

        if (cancelled)
        {
            SummaryText = L.T($"Rensningen avbröts. {ByteSize.Format(freed)} hann frigöras.", $"The cleaning was cancelled. {ByteSize.Format(freed)} had been freed.");
            return;
        }

        bool onlyCookies = toClean.All(c => c.Target is CookieTarget);
        string cookieText = toClean.Any(c => c.Target is CookieTarget)
            ? cookies == 1 ? L.T("1 kaka togs bort.", "1 cookie was deleted.") : L.T($"{cookies:N0} kakor togs bort.", $"{cookies:N0} cookies were deleted.")
            : "";
        string freedText = onlyCookies ? cookieText : L.T($"{ByteSize.Format(freed)} frigjordes. {cookieText}", $"{ByteSize.Format(freed)} freed. {cookieText}").TrimEnd();
        SummaryText = L.T($"Klart! {freedText} {skippedText}", $"Done! {freedText} {skippedText}").TrimEnd();

        string message = freedText;
        if (skipped > 0)
        {
            message += L.T($"\n\n{skippedText} De kan rensas nästa gång, när programmen är stängda.", $"\n\n{skippedText} They can be cleaned next time, when the programs are closed.");
        }

        if (cookieNotes.Count > 0)
        {
            message += L.T($"\n\nKakor som lämnades kvar: {string.Join(", ", cookieNotes.Distinct())}. Stäng webbläsaren och försök igen.", $"\n\nCookies that were left: {string.Join(", ", cookieNotes.Distinct())}. Close the browser and try again.");
        }

        if (restoreText.Length > 0)
        {
            message += $"\n\n{restoreText}";
        }

        Dialog.Show(L.T("Rensningen är klar", "The cleaning is done"), message, DialogKind.Success);
    }

    /// <summary>Frågar före rensningen och varnar för program som är igång.</summary>
    private bool ConfirmClean(List<CleanCategoryViewModel> toClean)
    {
        long total = toClean.Sum(c => c.FoundBytes);
        bool unknown = toClean.Any(c => c.SizeUnknown);
        string title = unknown
            ? total > 0 ? L.T($"Rensa minst {ByteSize.Format(total)}?", $"Clean at least {ByteSize.Format(total)}?") : L.T("Starta rensningen?", "Start cleaning?")
            : total > 0 ? L.T($"Rensa {ByteSize.Format(total)}?", $"Clean {ByteSize.Format(total)}?") : L.T("Starta rensningen?", "Start cleaning?");

        var lines = new List<string>();
        var permanent = toClean.Where(c => !c.UsesRecycleBin).ToList();
        var recycled = toClean.Where(c => c.UsesRecycleBin).ToList();
        if (permanent.Count > 0)
        {
            lines.Add(L.T("Filerna tas bort permanent och kan inte återställas.", "The files are deleted permanently and cannot be restored."));
        }

        if (recycled.Count > 0)
        {
            lines.Add(L.T($"{string.Join(", ", recycled.Select(c => c.Name))}: filerna flyttas till papperskorgen.", $"{string.Join(", ", recycled.Select(c => c.Name))}: the files are moved to the Recycle Bin."));
        }

        if (toClean.Any(c => c.Target is CookieTarget { TrackersOnly: false }))
        {
            lines.Add(L.T("Alla kakor är valt: du loggas ut från nästan alla webbplatser och behöver logga in igen. Se till att du kan dina lösenord.", "All cookies is selected: you will be signed out of almost all websites and need to sign in again. Make sure you know your passwords."));
        }

        if (toClean.Any(c => c.Target is ComponentCleanupTarget))
        {
            lines.Add(L.T("Windows komponentrensning kan ta 5–20 minuter.", "Windows component cleanup can take 5–20 minutes."));
        }

        if (!Dialog.Confirm(title, string.Join("\n\n", lines), L.T("Rensa", "Clean"), DialogKind.Warning))
        {
            return false;
        }

        if (!AppSettings.Current.WarnWhenProgramsRunning)
        {
            return true;
        }

        var running = toClean
            .SelectMany(c => c.Target.RunningProcesses())
            .Select(p => ProcessDisplayNames.TryGetValue(p, out string? name) ? name : p)
            .Distinct()
            .ToList();
        if (running.Count == 0)
        {
            return true;
        }

        return Dialog.Confirm(
            L.T($"{string.Join(", ", running)} är igång", $"{string.Join(", ", running)} is running"),
            L.T("Filer som används av ett öppet program kan inte tas bort. Stäng programmen först för bästa resultat, eller rensa ändå så tas resten bort.", "Files used by an open program cannot be deleted. Close the programs first for the best result, or clean anyway to delete the rest.")
            + (toClean.Any(c => c.Target is CookieTarget) ? L.T("\n\nKakorna i en webbläsare som är igång lämnas orörda. Edge kan vara igång i bakgrunden även när fönstret är stängt.", "\n\nCookies in a browser that is running are left untouched. Edge can be running in the background even when its window is closed.") : ""),
            L.T("Rensa ändå", "Clean anyway"),
            DialogKind.Warning);
    }

    private void OnCategoryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CleanCategoryViewModel.IsSelected) || sender is not CleanCategoryViewModel category)
        {
            return;
        }

        if (category.Target.RememberSelection)
        {
            AppSettings.Current.CategorySelection[category.Target.Key] = category.IsSelected;
            AppSettings.Current.Save();
        }

        if (!IsBusy && Categories.Any(c => c.State == CategoryState.Scanned))
        {
            UpdateSelectionSummary();
        }
    }

    private void UpdateSelectionSummary()
    {
        var selected = SelectedToClean.ToList();
        long total = selected.Sum(c => c.FoundBytes);
        bool unknown = selected.Any(c => c.SizeUnknown);
        SummaryText = (total > 0, unknown) switch
        {
            (true, false) => L.T($"{ByteSize.Format(total)} kan rensas bland de valda kategorierna.", $"{ByteSize.Format(total)} can be cleaned in the selected categories."),
            (true, true) => L.T($"Minst {ByteSize.Format(total)} kan rensas bland de valda kategorierna.", $"At least {ByteSize.Format(total)} can be cleaned in the selected categories."),
            (false, true) => L.T("Komponentrensningens storlek visas efter rensningen.", "The size of the component cleanup is shown after cleaning."),
            _ => L.T("Det finns inget att rensa bland de valda kategorierna.", "There is nothing to clean in the selected categories."),
        };

        // Spårarna ingår i "Alla kakor", så de räknas inte två gånger om båda är valda.
        int cookies = selected.Where(c => c.Target is CookieTarget).Select(c => c.FoundFiles).DefaultIfEmpty(0).Max();
        if (cookies > 0)
        {
            string cookieText = L.T($"{(cookies == 1 ? "1 kaka" : $"{cookies:N0} kakor")} kan tas bort.", $"{(cookies == 1 ? "1 cookie" : $"{cookies:N0} cookies")} can be deleted.");
            SummaryText = total > 0 || unknown ? $"{SummaryText} {cookieText}" : cookieText;
        }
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

            string label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? L.T("Lokal disk", "Local disk") : drive.VolumeLabel;
            DriveText = L.T($"{label} ({root.TrimEnd('\\')}) – {ByteSize.Format(drive.AvailableFreeSpace)} ledigt av {ByteSize.Format(drive.TotalSize)}", $"{label} ({root.TrimEnd('\\')}) – {ByteSize.Format(drive.AvailableFreeSpace)} free of {ByteSize.Format(drive.TotalSize)}");
            DriveUsedPercent = 100.0 * (drive.TotalSize - drive.TotalFreeSpace) / drive.TotalSize;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DriveText = "";
        }
    }
}
