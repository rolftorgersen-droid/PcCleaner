using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using PcCleaner.Core;
using PcCleaner.Core.Cleaning;
using PcCleaner.Core.Startup;
using PcCleaner.Core.Storage;
using PcCleaner.Core.SystemTools;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>
/// Startsidan: datorns status i korthet, Snabbrensa och konkreta förslag.
/// Snabbrensa tar bara säkra kategorier som inte kräver administratör, inte
/// tömmer papperskorgen och hoppar över program som är igång.
/// </summary>
public sealed class OverviewViewModel : ObservableObject, ILoadOnDemand
{
    private const long LowSpaceBytes = 15L * 1024 * 1024 * 1024;

    private readonly Action<string> _navigate;
    private readonly UpdatesViewModel _updates;
    private bool _hasLoaded;
    private bool _isBusy;
    private string _driveText = "";
    private string _driveFreeText = "";
    private double _driveUsedPercent;
    private bool _driveLow;
    private string _junkText = L.T("Letar efter skräp…", "Looking for junk…");
    private long _junkBytes;
    private string _startupText = L.T("Läser autostart…", "Reading startup programs…");
    private string _updatesText = L.T("Letar efter programuppdateringar…", "Checking for program updates…");
    private string _lastCleanText = "";
    private List<CleanTarget> _quickTargets = [];
    private IReadOnlyList<StartupEntry> _startup = [];
    private long _recycleBinBytes;

    public OverviewViewModel(Action<string> navigate, UpdatesViewModel updates)
    {
        _navigate = navigate;
        _updates = updates;
        _updates.PropertyChanged += OnUpdatesChanged;

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        QuickCleanCommand = new AsyncRelayCommand(QuickCleanAsync, () => !IsBusy && _junkBytes > 0);
        GoCommand = new RelayCommand<string>(page => _navigate(page ?? ""));
    }

    public string Title => L.T("Översikt", "Overview");

    public ObservableCollection<Recommendation> Recommendations { get; } = [];

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand QuickCleanCommand { get; }

    public RelayCommand<string> GoCommand { get; }

    public string Greeting => $"{Environment.MachineName} · Windows {WindowsName}";

    private static string WindowsName => Environment.OSVersion.Version.Build >= 22000 ? "11" : "10";

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public string DriveText
    {
        get => _driveText;
        private set => SetProperty(ref _driveText, value);
    }

    public string DriveFreeText
    {
        get => _driveFreeText;
        private set => SetProperty(ref _driveFreeText, value);
    }

    public double DriveUsedPercent
    {
        get => _driveUsedPercent;
        private set => SetProperty(ref _driveUsedPercent, value);
    }

    public bool DriveLow
    {
        get => _driveLow;
        private set => SetProperty(ref _driveLow, value);
    }

    public string JunkText
    {
        get => _junkText;
        private set => SetProperty(ref _junkText, value);
    }

    public string StartupText
    {
        get => _startupText;
        private set => SetProperty(ref _startupText, value);
    }

    public string UpdatesText
    {
        get => _updatesText;
        private set => SetProperty(ref _updatesText, value);
    }

    public string LastCleanText
    {
        get => _lastCleanText;
        private set => SetProperty(ref _lastCleanText, value);
    }

    public void EnsureLoaded()
    {
        if (!_hasLoaded)
        {
            _hasLoaded = true;
            RefreshCommand.Execute(null);
            _updates.EnsureLoaded();
        }
    }

    private async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            UpdateDrive();
            LastCleanText = CleanHistory.SummaryText;

            var junkTask = Task.Run(ScanQuickTargets);
            var startupTask = Task.Run(StartupManager.GetAll);
            var recycleTask = Task.Run(() => new RecycleBinTarget().Scan(CancellationToken.None).Bytes);

            (_quickTargets, _junkBytes) = await junkTask;
            JunkText = _junkBytes > 0
                ? L.T($"{ByteSize.Format(_junkBytes)} tillfälliga filer och cache kan rensas direkt.", $"{ByteSize.Format(_junkBytes)} of temporary files and cache can be cleaned right away.")
                : L.T("Det finns inget skräp att rensa just nu.", "There is no junk to clean right now.");

            _startup = await startupTask;
            int enabled = _startup.Count(s => s.IsEnabled);
            StartupText = L.T($"{enabled} av {_startup.Count} program startar automatiskt när du loggar in.", $"{enabled} of {_startup.Count} programs start automatically when you sign in.");

            _recycleBinBytes = await recycleTask;
            UpdateUpdatesText();
            BuildRecommendations();
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Säkra kategorier för Snabbrensa och hur mycket de innehåller.</summary>
    private static (List<CleanTarget> Targets, long Bytes) ScanQuickTargets()
    {
        var targets = CleanTargets.CreateDefault()
            .Where(AutoClean.IsQuickSafe)
            .ToList();

        long total = 0;
        var withContent = new List<CleanTarget>();
        foreach (var target in targets)
        {
            try
            {
                var scan = target.Scan(CancellationToken.None);
                if (scan.Files > 0)
                {
                    total += scan.Bytes;
                    withContent.Add(target);
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Översikt: {target.Name} kunde inte analyseras: {ex.Message}");
            }
        }

        return (withContent, total);
    }

    private async Task QuickCleanAsync()
    {
        var running = _quickTargets.Where(t => t.RunningProcesses().Count > 0).ToList();
        var targets = _quickTargets.Except(running).ToList();
        if (targets.Count == 0)
        {
            Dialog.Show(L.T("Inget att rensa just nu", "Nothing to clean right now"), L.T("Programmen vars cache kan rensas är igång. Stäng dem och försök igen, eller välj själv under Rensning.", "The programs whose cache can be cleaned are running. Close them and try again, or choose yourself under Cleanup."));
            return;
        }

        string skippedText = running.Count > 0
            ? L.T($"\n\nHoppar över {string.Join(", ", running.Select(t => t.Name))} eftersom programmet är igång.", $"\n\nSkipping {string.Join(", ", running.Select(t => t.Name))} because the program is running.")
            : "";
        if (!Dialog.Confirm(
                L.T("Snabbrensa?", "Quick clean?"),
                L.T($"Tar bort tillfälliga filer och cache: {string.Join(", ", targets.Select(t => t.Name))}. Papperskorgen och dina egna filer rörs inte.{skippedText}", $"Deletes temporary files and cache: {string.Join(", ", targets.Select(t => t.Name))}. The Recycle Bin and your own files are not touched.{skippedText}"),
                L.T("Rensa", "Clean"),
                DialogKind.Question))
        {
            return;
        }

        IsBusy = true;
        long freed = 0;
        int deleted = 0;
        try
        {
            JunkText = L.T("Rensar…", "Cleaning…");
            foreach (var target in targets)
            {
                var result = await Task.Run(() => target.Clean(null, CancellationToken.None));
                freed += result.BytesFreed;
                deleted += result.FilesDeleted;
            }
        }
        finally
        {
            IsBusy = false;
        }

        if (deleted > 0 || freed > 0)
        {
            CleanHistory.Add(new CleanRecord(DateTime.Now, freed, deleted));
        }

        Log.Info($"Snabbrensa: {ByteSize.Format(freed)}, {deleted} filer.");
        Dialog.Show(L.T("Snabbrensningen är klar", "The quick clean is done"), L.T($"{ByteSize.Format(freed)} frigjordes på datorn.", $"{ByteSize.Format(freed)} was freed on the computer."), DialogKind.Success);
        await LoadAsync();
    }

    private void UpdateDrive()
    {
        try
        {
            var drive = new DriveInfo(SystemDrive.Root);
            if (!drive.IsReady || drive.TotalSize <= 0)
            {
                return;
            }

            string label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? L.T("Lokal disk", "Local disk") : drive.VolumeLabel;
            DriveText = $"{label} ({SystemDrive.Letter})";
            DriveFreeText = L.T($"{ByteSize.Format(drive.AvailableFreeSpace)} ledigt av {ByteSize.Format(drive.TotalSize)}", $"{ByteSize.Format(drive.AvailableFreeSpace)} free of {ByteSize.Format(drive.TotalSize)}");
            DriveUsedPercent = 100.0 * (drive.TotalSize - drive.TotalFreeSpace) / drive.TotalSize;
            DriveLow = drive.AvailableFreeSpace < LowSpaceBytes || DriveUsedPercent >= 90;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DriveText = "";
        }
    }

    private void OnUpdatesChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(UpdatesViewModel.IsLoaded) or nameof(UpdatesViewModel.AvailableCount) or nameof(UpdatesViewModel.IsBusy))
        {
            UpdateUpdatesText();
            if (_hasLoaded && !IsBusy && !_updates.IsBusy)
            {
                BuildRecommendations();
            }
        }
    }

    private void UpdateUpdatesText()
    {
        if (_updates.WingetMissing)
        {
            UpdatesText = L.T("Programuppdateringar kräver Windows Pakethanterare (winget).", "Program updates require Windows Package Manager (winget).");
        }
        else if (!_updates.IsLoaded || _updates.IsBusy)
        {
            UpdatesText = L.T("Letar efter programuppdateringar…", "Checking for program updates…");
        }
        else
        {
            int count = _updates.AvailableCount;
            UpdatesText = count switch
            {
                0 => L.T("Alla program är uppdaterade.", "All programs are up to date."),
                1 => L.T("1 program har en nyare version.", "1 program has a newer version."),
                _ => L.T($"{count} program har en nyare version.", $"{count} programs have a newer version."),
            };
        }
    }

    private void BuildRecommendations()
    {
        Recommendations.Clear();

        if (DriveLow)
        {
            Recommendations.Add(new Recommendation(
                "",
                L.T($"Det är ont om plats på {SystemDrive.Letter}", $"{SystemDrive.Letter} is low on space"),
                L.T($"{DriveFreeText}. Windows behöver ledigt utrymme för uppdateringar. Diskanalysen visar vad som tar plats.", $"{DriveFreeText}. Windows needs free space for updates. The disk analysis shows what takes up space."),
                L.T("Öppna Diskanalys", "Open Disk analysis"),
                () => _navigate(Pages.DiskAnalysis),
                isWarning: true));
        }

        if (_junkBytes >= 200L * 1024 * 1024)
        {
            Recommendations.Add(new Recommendation(
                "",
                L.T($"{ByteSize.Format(_junkBytes)} skräp kan rensas", $"{ByteSize.Format(_junkBytes)} of junk can be cleaned"),
                L.T("Tillfälliga filer och cache som skapas igen vid behov.", "Temporary files and cache that are created again when needed."),
                L.T("Snabbrensa", "Quick clean"),
                () => QuickCleanCommand.Execute(null)));
        }

        if (_recycleBinBytes >= 1024L * 1024 * 1024)
        {
            Recommendations.Add(new Recommendation(
                "",
                L.T($"Papperskorgen innehåller {ByteSize.Format(_recycleBinBytes)}", $"The Recycle Bin contains {ByteSize.Format(_recycleBinBytes)}"),
                L.T("Töm den under Rensning om du inte behöver något därifrån.", "Empty it under Cleanup if you do not need anything from it."),
                L.T("Gå till Rensning", "Go to Cleanup"),
                () => _navigate(Pages.Cleaning)));
        }

        int enabled = _startup.Count(s => s.IsEnabled);
        if (enabled >= 8)
        {
            Recommendations.Add(new Recommendation(
                "",
                L.T($"{enabled} program startar automatiskt", $"{enabled} programs start automatically"),
                L.T("Många program i autostart gör att datorn startar långsammare. Stäng av dem du inte behöver direkt – de kan alltid slås på igen.", "Many startup programs make the computer start more slowly. Turn off the ones you do not need right away – they can always be turned on again."),
                L.T("Gå till Autostart", "Go to Startup"),
                () => _navigate(Pages.Startup)));
        }

        int broken = _startup.Count(s => s.IsBroken);
        if (broken > 0)
        {
            Recommendations.Add(new Recommendation(
                "",
                broken == 1 ? L.T("1 trasig autostartpost", "1 broken startup entry") : L.T($"{broken} trasiga autostartposter", $"{broken} broken startup entries"),
                L.T("Posterna pekar på program som inte finns längre och kan tas bort.", "The entries point to programs that no longer exist and can be removed."),
                L.T("Gå till Autostart", "Go to Startup"),
                () => _navigate(Pages.Startup)));
        }

        if (_updates.IsLoaded && !_updates.IsBusy && _updates.AvailableCount > 0)
        {
            Recommendations.Add(new Recommendation(
                "",
                _updates.AvailableCount == 1 ? L.T("1 program kan uppdateras", "1 program can be updated") : L.T($"{_updates.AvailableCount} program kan uppdateras", $"{_updates.AvailableCount} programs can be updated"),
                L.T("Nya versioner rättar ofta säkerhetsluckor.", "New versions often fix security holes."),
                L.T("Visa uppdateringar", "Show updates"),
                () => _navigate(Pages.Updates)));
        }

        var history = CleanHistory.Records;
        if (history.Count == 0 || history[^1].Date < DateTime.Now.AddDays(-30))
        {
            Recommendations.Add(new Recommendation(
                "",
                history.Count == 0 ? L.T("Du har inte rensat med PcCleaner ännu", "You have not cleaned with PcCleaner yet") : L.T("Det är över en månad sedan du rensade", "It has been over a month since you last cleaned"),
                L.T("Analysera för att se hur mycket som kan rensas, även Windows egna filer.", "Analyze to see how much can be cleaned, including Windows' own files."),
                L.T("Gå till Rensning", "Go to Cleanup"),
                () => _navigate(Pages.Cleaning)));
        }

        if (Directory.Exists(Path.Combine(SystemDrive.Root, "Windows.old")))
        {
            Recommendations.Add(new Recommendation(
                "",
                L.T("Den förra Windows-installationen finns kvar", "The previous Windows installation is still there"),
                L.T("Windows.old tar ofta 10–30 GB. Den kan rensas under Rensning när PcCleaner körs som administratör.", "Windows.old often takes up 10–30 GB. It can be removed under Cleanup when PcCleaner is run as administrator."),
                L.T("Gå till Rensning", "Go to Cleanup"),
                () => _navigate(Pages.Cleaning)));
        }

        if (Recommendations.Count == 0)
        {
            Recommendations.Add(new Recommendation(
                "",
                L.T("Allt ser bra ut", "Everything looks good"),
                L.T("Inget behöver göras just nu.", "Nothing needs to be done right now."),
                L.T("Uppdatera", "Refresh"),
                () => RefreshCommand.Execute(null)));
        }
    }
}
