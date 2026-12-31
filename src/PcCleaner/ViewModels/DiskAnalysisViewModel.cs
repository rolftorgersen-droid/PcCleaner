using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using PcCleaner.Core;
using PcCleaner.Core.Cleaning;
using PcCleaner.Core.DiskAnalysis;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>En enhet att analysera.</summary>
public sealed record DriveOption(string Root, string Text)
{
    public override string ToString() => Text;
}

/// <summary>En filtyp i stapeln "Vad tar plats": t.ex. Filmer 42 GB (35 %).</summary>
public sealed record KindBar(string Name, string SizeText, double Percent, string Color)
{
    /// <summary>Bredd i stapeln, som ritas 1000 punkter bred och skalas till fönstret.</summary>
    public double BarWidth => Math.Max(0, Percent * 10);

    public string Label => L.T($"{Name} {SizeText} ({Percent:0} %)", $"{Name} {SizeText} ({Percent:0}%)");
}

/// <summary>Sidan Diskanalys: vilka mappar och filer som tar mest plats.</summary>
public sealed class DiskAnalysisViewModel : ObservableObject
{
    private DriveOption? _selectedDrive;
    private DiskScanResult? _result;
    private FolderNode? _current;
    private DiskEntry? _selectedEntry;
    private bool _isBusy;
    private bool _showLargestFiles;
    private string _statusText = L.T("Välj en enhet och klicka på Analysera för att se vad som tar plats.", "Choose a drive and click Analyze to see what takes up space.");
    private CancellationTokenSource? _cts;

    public DiskAnalysisViewModel()
    {
        LoadDrives();

        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsBusy && SelectedDrive is not null);
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsBusy && _cts is { IsCancellationRequested: false });
        UpCommand = new RelayCommand(GoUp, () => !IsBusy && !ShowLargestFiles && _current?.Parent is not null);
        OpenCommand = new RelayCommand(OpenSelected, () => !IsBusy && SelectedEntry is not null);
        ShowInExplorerCommand = new RelayCommand(ShowInExplorer, () => SelectedEntry is not null || _current is not null);
        RecycleCommand = new AsyncRelayCommand(RecycleAsync, () => !IsBusy && SelectedEntry is not null);
        RestartAsAdminCommand = new RelayCommand(() => AdminActions.Restart(Pages.DiskAnalysis));
    }

    public string Title => L.T("Diskanalys", "Disk analysis");

    public ObservableCollection<DriveOption> Drives { get; } = [];

    public ObservableCollection<DiskEntry> Entries { get; } = [];

    public AsyncRelayCommand ScanCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand UpCommand { get; }

    public RelayCommand OpenCommand { get; }

    public RelayCommand ShowInExplorerCommand { get; }

    public AsyncRelayCommand RecycleCommand { get; }

    public RelayCommand RestartAsAdminCommand { get; }

    public bool ShowAdminBanner => !AdminHelper.IsRunningAsAdmin;

    public bool HasResult => _result is not null;

    /// <summary>Hur mycket varje filtyp tar i mappen som visas (bilder, filmer …).</summary>
    public ObservableCollection<KindBar> KindBars { get; } = [];

    public bool HasKindBars => KindBars.Count > 0;

    private (string Title, string Text)? _systemNote;

    /// <summary>Förklaring när den markerade raden (eller mappen) är en känd systemfil, t.ex. hiberfil.sys.</summary>
    public string SystemNoteTitle => _systemNote?.Title ?? "";

    public string SystemNoteText => _systemNote?.Text ?? "";

    public bool HasSystemNote => _systemNote is not null;

    private void UpdateSystemNote()
    {
        _systemNote = SystemItems.Explain(SelectedEntry?.FullPath) ?? SystemItems.Explain(ShowLargestFiles ? null : _current?.FullPath);
        OnPropertyChanged(nameof(SystemNoteTitle));
        OnPropertyChanged(nameof(SystemNoteText));
        OnPropertyChanged(nameof(HasSystemNote));
    }

    private void UpdateKindBars()
    {
        KindBars.Clear();
        if (!ShowLargestFiles && _current is { Size: > 0 } folder)
        {
            for (int k = 0; k < FileKinds.Count; k++)
            {
                long bytes = folder.KindSizes[k];
                if (bytes <= 0)
                {
                    continue;
                }

                var kind = (FileKind)k;
                KindBars.Add(new KindBar(FileKinds.Name(kind), ByteSize.Format(bytes), 100.0 * bytes / folder.Size, FileKinds.Color(kind)));
            }
        }

        OnPropertyChanged(nameof(HasKindBars));
    }

    public DriveOption? SelectedDrive
    {
        get => _selectedDrive;
        set => SetProperty(ref _selectedDrive, value);
    }

    public DiskEntry? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (SetProperty(ref _selectedEntry, value))
            {
                UpdateSystemNote();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>Visar de största filerna på hela enheten i stället för mappträdet.</summary>
    public bool ShowLargestFiles
    {
        get => _showLargestFiles;
        set
        {
            if (SetProperty(ref _showLargestFiles, value))
            {
                OnPropertyChanged(nameof(ShowFolders));
                RefreshEntries();
            }
        }
    }

    public bool ShowFolders
    {
        get => !ShowLargestFiles;
        set => ShowLargestFiles = !value;
    }

    /// <summary>Var i mappträdet du är, t.ex. "C:\Users\Namn\Videos".</summary>
    public string PathText => ShowLargestFiles
        ? L.T($"De {_result?.LargestFiles.Count ?? 0} största filerna på {_result?.Root.FullPath}", $"The {_result?.LargestFiles.Count ?? 0} largest files on {_result?.Root.FullPath}")
        : _current?.FullPath ?? "";

    public string CurrentSizeText => _current is null ? "" : L.T($"{ByteSize.Format(_current.Size)} · {_current.Files:N0} filer", $"{ByteSize.Format(_current.Size)} · {_current.Files:N0} files");

    private void LoadDrives()
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady || drive.DriveType is not (DriveType.Fixed or DriveType.Removable))
                {
                    continue;
                }

                string label = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                    ? drive.DriveType == DriveType.Removable ? L.T("Flyttbar disk", "Removable disk") : L.T("Lokal disk", "Local disk")
                    : drive.VolumeLabel;
                Drives.Add(new DriveOption(
                    drive.RootDirectory.FullName,
                    L.T($"{label} ({drive.Name.TrimEnd('\\')}) – {ByteSize.Format(drive.TotalSize - drive.TotalFreeSpace)} använt av {ByteSize.Format(drive.TotalSize)}", $"{label} ({drive.Name.TrimEnd('\\')}) – {ByteSize.Format(drive.TotalSize - drive.TotalFreeSpace)} used of {ByteSize.Format(drive.TotalSize)}")));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Enheten gick inte att läsa; visa den inte.
            }
        }

        string system = Path.GetPathRoot(Environment.SystemDirectory) ?? "";
        SelectedDrive = Drives.FirstOrDefault(d => string.Equals(d.Root, system, StringComparison.OrdinalIgnoreCase)) ?? Drives.FirstOrDefault();
    }

    private async Task ScanAsync()
    {
        if (SelectedDrive is not { } drive)
        {
            return;
        }

        IsBusy = true;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        Entries.Clear();
        StatusText = L.T("Analyserar…", "Analyzing…");
        try
        {
            var progress = new Progress<DiskScanProgress>(p =>
                StatusText = L.T($"Analyserar… {p.Folders:N0} mappar, {p.Files:N0} filer, {ByteSize.Format(p.Bytes)}\n{p.Current}", $"Analyzing… {p.Folders:N0} folders, {p.Files:N0} files, {ByteSize.Format(p.Bytes)}\n{p.Current}"));

            var result = await Task.Run(() => DiskScanner.Scan(drive.Root, progress, ct), ct);
            _result = result;
            _current = result.Root;
            ShowLargestFiles = false;
            OnPropertyChanged(nameof(HasResult));
            RefreshEntries();

            string denied = result.InaccessibleFolders > 0
                ? L.T($" {result.InaccessibleFolders:N0} mappar kunde inte läsas{(AdminHelper.IsRunningAsAdmin ? "" : " – starta om som administratör för att se allt")}.", $" {result.InaccessibleFolders:N0} folders could not be read{(AdminHelper.IsRunningAsAdmin ? "" : " – restart as administrator to see everything")}.")
                : "";
            StatusText = L.T($"Klart på {result.Duration.TotalSeconds:0} sekunder: {ByteSize.Format(result.Root.Size)} i {result.Root.Files:N0} filer.{denied} Dubbelklicka på en mapp för att se vad den innehåller.", $"Done in {result.Duration.TotalSeconds:0} seconds: {ByteSize.Format(result.Root.Size)} in {result.Root.Files:N0} files.{denied} Double-click a folder to see what it contains.");
            Log.Info($"Diskanalys av {drive.Root}: {ByteSize.Format(result.Root.Size)}, {result.Root.Files} filer, {result.Duration.TotalSeconds:0} s.");
        }
        catch (OperationCanceledException)
        {
            StatusText = L.T("Analysen avbröts.", "The analysis was cancelled.");
        }
        finally
        {
            IsBusy = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    /// <summary>Öppnar den markerade mappen, eller visar filen i Utforskaren.</summary>
    public void OpenSelected()
    {
        if (SelectedEntry is not { } entry)
        {
            return;
        }

        if (entry.Folder is { } folder && !ShowLargestFiles)
        {
            _current = folder;
            RefreshEntries();
        }
        else
        {
            ShowInExplorer();
        }
    }

    private void GoUp()
    {
        if (_current?.Parent is { } parent)
        {
            string from = _current.FullPath;
            _current = parent;
            RefreshEntries();
            SelectedEntry = Entries.FirstOrDefault(e => e.FullPath == from);
        }
    }

    private void RefreshEntries()
    {
        Entries.Clear();
        SelectedEntry = null;
        OnPropertyChanged(nameof(PathText));
        OnPropertyChanged(nameof(CurrentSizeText));
        UpdateKindBars();
        UpdateSystemNote();

        if (_result is null)
        {
            return;
        }

        if (ShowLargestFiles)
        {
            long total = Math.Max(1, _result.Root.Size);
            foreach (var file in _result.LargestFiles.Where(f => File.Exists(f.Path)))
            {
                Entries.Add(new DiskEntry(Path.GetFileName(file.Path), file.Path, file.Bytes, 100.0 * file.Bytes / total, null, 0,
                    file.Modified, Path.GetDirectoryName(file.Path)));
            }

            return;
        }

        if (_current is not { } current)
        {
            return;
        }

        long size = Math.Max(1, current.Size);
        var rows = new List<DiskEntry>();
        rows.AddRange(current.Children.Select(c => new DiskEntry(c.Name, c.FullPath, c.Size, 100.0 * c.Size / size, c, c.Files, null)));

        // Filerna direkt i mappen läses när mappen öppnas (analysen sparar bara mapparnas storlek).
        try
        {
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 };
            foreach (var file in new DirectoryInfo(current.FullPath).EnumerateFiles("*", options))
            {
                try
                {
                    rows.Add(new DiskEntry(file.Name, file.FullName, file.Length, 100.0 * file.Length / size, null, 0, file.LastWriteTime));
                }
                catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
                {
                    // Filen försvann.
                }
            }
        }
        catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
        {
            // Mappen gick inte att läsa.
        }

        foreach (var row in rows.OrderByDescending(r => r.Size))
        {
            Entries.Add(row);
        }
    }

    private void ShowInExplorer()
    {
        string? path = SelectedEntry?.FullPath ?? _current?.FullPath;
        if (path is null)
        {
            return;
        }

        try
        {
            string args = File.Exists(path) || (SelectedEntry is not null && Directory.Exists(path))
                ? $"/select,\"{path}\""
                : $"\"{path}\"";
            Process.Start(new ProcessStartInfo("explorer.exe", args) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning($"Utforskaren kunde inte öppnas: {ex.Message}");
        }
    }

    private async Task RecycleAsync()
    {
        if (SelectedEntry is not { } entry)
        {
            return;
        }

        if (ProtectedPaths.WhyProtected(entry.FullPath) is { } reason)
        {
            Dialog.Show(L.T($"{entry.Name} kan inte tas bort här", $"{entry.Name} cannot be deleted here"), reason, DialogKind.Info);
            return;
        }

        string what = entry.IsFolder ? L.T($"mappen {entry.Name} med {entry.Files:N0} filer", $"the folder {entry.Name} with {entry.Files:N0} files") : L.T($"filen {entry.Name}", $"the file {entry.Name}");
        string extra = ProtectedPaths.IsInAppData(entry.FullPath)
            ? L.T("\n\nObs! Den ligger i AppData, där program sparar inställningar och data. Ta bara bort den om du vet att programmet inte används längre.", "\n\nNote! It is in AppData, where programs store settings and data. Only delete it if you know that the program is no longer used.")
            : "";
        if (!Dialog.Confirm(
                L.T($"Flytta {ByteSize.Format(entry.Size)} till papperskorgen?", $"Move {ByteSize.Format(entry.Size)} to the Recycle Bin?"),
                L.T($"{what[..1].ToUpperInvariant()}{what[1..]} flyttas till papperskorgen och kan återställas därifrån.\n\n{entry.FullPath}{extra}", $"{what[..1].ToUpperInvariant()}{what[1..]} is moved to the Recycle Bin and can be restored from there.\n\n{entry.FullPath}{extra}"),
                L.T("Flytta till papperskorgen", "Move to Recycle Bin"),
                DialogKind.Warning))
        {
            return;
        }

        IsBusy = true;
        try
        {
            bool ok = await Task.Run(() => ShellFiles.MoveToRecycleBin(entry.FullPath));
            if (!ok)
            {
                Dialog.Show(L.T("Det gick inte att flytta", "Could not move it"), L.T("Filen eller något i mappen används just nu, eller så saknas behörighet. Stäng programmen som använder den och försök igen.", "The file or something in the folder is in use right now, or you do not have permission. Close the programs that use it and try again."), DialogKind.Warning);
                return;
            }

            Log.Info($"Diskanalys: flyttade {entry.FullPath} ({ByteSize.Format(entry.Size)}) till papperskorgen.");

            // Uppdatera storlekarna i trädet utan att analysera om.
            if (_result is not null)
            {
                if (entry.Folder is { } folder)
                {
                    folder.Parent?.Children.Remove(folder);
                    folder.Parent?.Subtract(entry.Size, entry.Files, folder.KindSizes);
                }
                else
                {
                    string? dir = Path.GetDirectoryName(entry.FullPath);
                    var owner = dir is null ? null : _result.Root.Find(dir);
                    var kinds = new long[FileKinds.Count];
                    kinds[(int)FileKinds.Of(entry.Name)] = entry.Size;
                    owner?.Subtract(entry.Size, 1, kinds);
                }
            }

            StatusText = L.T($"{entry.Name} flyttades till papperskorgen ({ByteSize.Format(entry.Size)}).", $"{entry.Name} was moved to the Recycle Bin ({ByteSize.Format(entry.Size)}).");
            RefreshEntries();
        }
        finally
        {
            IsBusy = false;
        }
    }
}
