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
    private string _junkText = "Letar efter skräp…";
    private long _junkBytes;
    private string _startupText = "Läser autostart…";
    private string _updatesText = "Letar efter programuppdateringar…";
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

    public string Title => "Översikt";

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
                ? $"{ByteSize.Format(_junkBytes)} tillfälliga filer och cache kan rensas direkt."
                : "Det finns inget skräp att rensa just nu.";

            _startup = await startupTask;
            int enabled = _startup.Count(s => s.IsEnabled);
            StartupText = $"{enabled} av {_startup.Count} program startar automatiskt när du loggar in.";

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
            .Where(t => t.IsAvailable && !t.RequiresAdmin && t.SelectedByDefault && !t.UsesRecycleBin && t is not RecycleBinTarget)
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
            Dialog.Show("Inget att rensa just nu", "Programmen vars cache kan rensas är igång. Stäng dem och försök igen, eller välj själv under Rensning.");
            return;
        }

        string skippedText = running.Count > 0
            ? $"\n\nHoppar över {string.Join(", ", running.Select(t => t.Name))} eftersom programmet är igång."
            : "";
        if (!Dialog.Confirm(
                "Snabbrensa?",
                $"Tar bort tillfälliga filer och cache: {string.Join(", ", targets.Select(t => t.Name))}. Papperskorgen och dina egna filer rörs inte.{skippedText}",
                "Rensa",
                DialogKind.Question))
        {
            return;
        }

        IsBusy = true;
        long freed = 0;
        int deleted = 0;
        try
        {
            JunkText = "Rensar…";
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
        Dialog.Show("Snabbrensningen är klar", $"{ByteSize.Format(freed)} frigjordes på datorn.", DialogKind.Success);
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

            string label = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? "Lokal disk" : drive.VolumeLabel;
            DriveText = $"{label} ({SystemDrive.Letter})";
            DriveFreeText = $"{ByteSize.Format(drive.AvailableFreeSpace)} ledigt av {ByteSize.Format(drive.TotalSize)}";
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
            UpdatesText = "Programuppdateringar kräver Windows Pakethanterare (winget).";
        }
        else if (!_updates.IsLoaded || _updates.IsBusy)
        {
            UpdatesText = "Letar efter programuppdateringar…";
        }
        else
        {
            int count = _updates.AvailableCount;
            UpdatesText = count switch
            {
                0 => "Alla program är uppdaterade.",
                1 => "1 program har en nyare version.",
                _ => $"{count} program har en nyare version.",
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
                $"Det är ont om plats på {SystemDrive.Letter}",
                $"{DriveFreeText}. Windows behöver ledigt utrymme för uppdateringar. Diskanalysen visar vad som tar plats.",
                "Öppna Diskanalys",
                () => _navigate("Diskanalys"),
                isWarning: true));
        }

        if (_junkBytes >= 200L * 1024 * 1024)
        {
            Recommendations.Add(new Recommendation(
                "",
                $"{ByteSize.Format(_junkBytes)} skräp kan rensas",
                "Tillfälliga filer och cache som skapas igen vid behov.",
                "Snabbrensa",
                () => QuickCleanCommand.Execute(null)));
        }

        if (_recycleBinBytes >= 1024L * 1024 * 1024)
        {
            Recommendations.Add(new Recommendation(
                "",
                $"Papperskorgen innehåller {ByteSize.Format(_recycleBinBytes)}",
                "Töm den under Rensning om du inte behöver något därifrån.",
                "Gå till Rensning",
                () => _navigate("Rensning")));
        }

        int enabled = _startup.Count(s => s.IsEnabled);
        if (enabled >= 8)
        {
            Recommendations.Add(new Recommendation(
                "",
                $"{enabled} program startar automatiskt",
                "Många program i autostart gör att datorn startar långsammare. Stäng av dem du inte behöver direkt – de kan alltid slås på igen.",
                "Gå till Autostart",
                () => _navigate("Autostart")));
        }

        int broken = _startup.Count(s => s.IsBroken);
        if (broken > 0)
        {
            Recommendations.Add(new Recommendation(
                "",
                broken == 1 ? "1 trasig autostartpost" : $"{broken} trasiga autostartposter",
                "Posterna pekar på program som inte finns längre och kan tas bort.",
                "Gå till Autostart",
                () => _navigate("Autostart")));
        }

        if (_updates.IsLoaded && !_updates.IsBusy && _updates.AvailableCount > 0)
        {
            Recommendations.Add(new Recommendation(
                "",
                _updates.AvailableCount == 1 ? "1 program kan uppdateras" : $"{_updates.AvailableCount} program kan uppdateras",
                "Nya versioner rättar ofta säkerhetsluckor.",
                "Visa uppdateringar",
                () => _navigate("Uppdateringar")));
        }

        var history = CleanHistory.Records;
        if (history.Count == 0 || history[^1].Date < DateTime.Now.AddDays(-30))
        {
            Recommendations.Add(new Recommendation(
                "",
                history.Count == 0 ? "Du har inte rensat med PcCleaner ännu" : "Det är över en månad sedan du rensade",
                "Analysera för att se hur mycket som kan rensas, även Windows egna filer.",
                "Gå till Rensning",
                () => _navigate("Rensning")));
        }

        if (Directory.Exists(Path.Combine(SystemDrive.Root, "Windows.old")))
        {
            Recommendations.Add(new Recommendation(
                "",
                "Den förra Windows-installationen finns kvar",
                "Windows.old tar ofta 10–30 GB. Den kan rensas under Rensning när PcCleaner körs som administratör.",
                "Gå till Rensning",
                () => _navigate("Rensning")));
        }

        if (Recommendations.Count == 0)
        {
            Recommendations.Add(new Recommendation(
                "",
                "Allt ser bra ut",
                "Inget behöver göras just nu.",
                "Uppdatera",
                () => RefreshCommand.Execute(null)));
        }
    }
}
