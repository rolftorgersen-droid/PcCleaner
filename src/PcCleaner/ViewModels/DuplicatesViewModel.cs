using System.Collections.ObjectModel;
using System.IO;
using Microsoft.Win32;
using PcCleaner.Core;
using PcCleaner.Core.DiskAnalysis;
using PcCleaner.Core.Duplicates;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Minsta filstorlek som jämförs.</summary>
public sealed record SizeOption(long Bytes, string Text)
{
    public override string ToString() => Text;
}

/// <summary>Sidan Dubbletter: hittar filer med exakt samma innehåll och flyttar valda kopior till papperskorgen.</summary>
public sealed class DuplicatesViewModel : ObservableObject
{
    // Fler grupper än så här blir oöverskådligt; de som tar mest plats visas först.
    private const int MaxShownGroups = 500;

    private bool _isBusy;
    private double _progress;
    private string _statusText = "Välj vilka mappar som ska jämföras och klicka på Sök. Inget tas bort förrän du själv har markerat det.";
    private string? _selectedFolder;
    private SizeOption _selectedSize;
    private CancellationTokenSource? _cts;

    public DuplicatesViewModel()
    {
        Sizes =
        [
            new SizeOption(1, "Alla storlekar"),
            new SizeOption(100 * 1024, "Större än 100 KB"),
            new SizeOption(1024 * 1024, "Större än 1 MB"),
            new SizeOption(10 * 1024 * 1024, "Större än 10 MB"),
        ];
        _selectedSize = Sizes[1];

        string[] standard =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            ShellFiles.DownloadsFolder,
        ];
        foreach (string folder in standard.Where(f => !string.IsNullOrEmpty(f) && Directory.Exists(f)))
        {
            Folders.Add(folder);
        }

        AddFolderCommand = new RelayCommand(AddFolders, () => !IsBusy);
        RemoveFolderCommand = new RelayCommand(RemoveFolder, () => !IsBusy && SelectedFolder is not null);
        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsBusy && Folders.Count > 0);
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsBusy && _cts is { IsCancellationRequested: false });
        MarkCopiesCommand = new RelayCommand(() => MarkAll(true), () => !IsBusy && Groups.Count > 0);
        ClearMarksCommand = new RelayCommand(() => MarkAll(false), () => !IsBusy && CheckedFiles.Any());
        RecycleCommand = new AsyncRelayCommand(RecycleAsync, () => !IsBusy && CheckedFiles.Any());
    }

    public string Title => "Dubbletter";

    public ObservableCollection<string> Folders { get; } = [];

    public ObservableCollection<DuplicateGroupViewModel> Groups { get; } = [];

    public IReadOnlyList<SizeOption> Sizes { get; }

    public RelayCommand AddFolderCommand { get; }

    public RelayCommand RemoveFolderCommand { get; }

    public AsyncRelayCommand ScanCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand MarkCopiesCommand { get; }

    public RelayCommand ClearMarksCommand { get; }

    public AsyncRelayCommand RecycleCommand { get; }

    public string? SelectedFolder
    {
        get => _selectedFolder;
        set => SetProperty(ref _selectedFolder, value);
    }

    public SizeOption SelectedSize
    {
        get => _selectedSize;
        set => SetProperty(ref _selectedSize, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanEdit));
            }
        }
    }

    public bool CanEdit => !IsBusy;

    public bool HasGroups => Groups.Count > 0;

    /// <summary>Förlopp 0–100 medan innehållet jämförs.</summary>
    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>T.ex. "3 filer markerade · 12 MB".</summary>
    public string MarkedText
    {
        get
        {
            int count = 0;
            long bytes = 0;
            foreach (var group in Groups)
            {
                int marked = group.Files.Count(f => f.IsChecked);
                count += marked;
                bytes += marked * group.FileSize;
            }

            return count == 0 ? "Inga filer markerade" : $"{(count == 1 ? "1 fil markerad" : $"{count:N0} filer markerade")} · {ByteSize.Format(bytes)}";
        }
    }

    private bool _suspendRefresh;

    private IEnumerable<DuplicateFileViewModel> CheckedFiles => Groups.SelectMany(g => g.Files).Where(f => f.IsChecked);

    private void AddFolders()
    {
        var dialog = new OpenFolderDialog { Title = "Välj mappar att leta dubbletter i", Multiselect = true };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        foreach (string folder in dialog.FolderNames)
        {
            if (WhyNotSearchable(folder) is { } reason)
            {
                Dialog.Show($"{folder} kan inte läggas till", reason);
            }
            else if (!Folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                Folders.Add(folder);
            }
        }
    }

    private static string? WhyNotSearchable(string folder)
    {
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        string? root = Path.GetPathRoot(full);
        try
        {
            if (root is null || root.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(root).DriveType != DriveType.Fixed)
            {
                return "Papperskorgen finns bara på datorns egna hårddiskar, så PcCleaner letar inte dubbletter på USB-minnen, NAS eller nätverksenheter.";
            }
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            return "Enheten kunde inte läsas.";
        }

        if (string.Equals(root, Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Path.TrimEndingDirectorySeparator(root), Path.TrimEndingDirectorySeparator(folder), StringComparison.OrdinalIgnoreCase))
        {
            return "Välj en mapp med dina egna filer i stället för hela Windows-disken. Windows och program har många likadana filer som måste finnas kvar.";
        }

        if (ProtectedPaths.IsInProtectedTree(full) || ProtectedPaths.IsInAppData(full + Path.DirectorySeparatorChar))
        {
            return "Mappen hör till Windows eller installerade program, som behöver sina filer även när de är likadana.";
        }

        return null;
    }

    private void RemoveFolder()
    {
        if (SelectedFolder is { } folder)
        {
            Folders.Remove(folder);
            SelectedFolder = null;
        }
    }

    private async Task ScanAsync()
    {
        IsBusy = true;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        Groups.Clear();
        OnGroupsChanged();
        Progress = 0;
        StatusText = "Letar filer…";
        try
        {
            var folders = Folders.ToList();
            long minBytes = SelectedSize.Bytes;
            var progress = new Progress<DuplicateProgress>(p =>
            {
                if (IsBusy)
                {
                    StatusText = p.Text;
                    Progress = p.Percent;
                }
            });

            var result = await Task.Run(() => DuplicateFinder.Find(folders, minBytes, progress, ct), ct);
            foreach (var group in result.Groups.Take(MaxShownGroups))
            {
                Groups.Add(new DuplicateGroupViewModel(group, OnMarksChanged));
            }

            OnGroupsChanged();
            string cloud = result.CloudOnly > 0
                ? $" {result.CloudOnly:N0} filer finns bara i molnet och jämfördes inte."
                : "";
            string more = result.Groups.Count > MaxShownGroups
                ? $" De {MaxShownGroups} som tar mest plats visas."
                : "";
            StatusText = result.Groups.Count == 0
                ? $"Inga dubbletter bland {result.FilesChecked:N0} filer.{cloud}"
                : $"{(result.Groups.Count == 1 ? "1 grupp" : $"{result.Groups.Count:N0} grupper")} med likadana filer bland {result.FilesChecked:N0} filer. {ByteSize.Format(result.Groups.Sum(g => g.Reclaimable))} kan frigöras.{more}{cloud}";
            Log.Info($"Dubbletter: {result.Groups.Count} grupper bland {result.FilesChecked} filer på {result.Duration.TotalSeconds:0} s.");
        }
        catch (OperationCanceledException)
        {
            StatusText = "Sökningen avbröts.";
        }
        finally
        {
            IsBusy = false;
            Progress = 0;
            _cts.Dispose();
            _cts = null;
        }
    }

    private void MarkAll(bool mark)
    {
        _suspendRefresh = true;
        foreach (var group in Groups)
        {
            group.MarkCopies(mark);
        }

        _suspendRefresh = false;
        OnMarksChanged();
    }

    private async Task RecycleAsync()
    {
        // En kopia och filen som ska finnas kvar, för varje markerad fil.
        var work = Groups
            .Select(g => (Group: g, Keep: g.Files.FirstOrDefault(f => !f.IsChecked), Copies: g.Files.Where(f => f.IsChecked).ToList()))
            .Where(w => w.Keep is not null && w.Copies.Count > 0)
            .ToList();
        int count = work.Sum(w => w.Copies.Count);
        if (count == 0)
        {
            return;
        }

        long total = work.Sum(w => w.Copies.Count * w.Group.FileSize);
        string oneDrive = Environment.GetEnvironmentVariable("OneDrive") ?? "";
        bool inCloud = oneDrive.Length > 0 && work.SelectMany(w => w.Copies)
            .Any(f => f.FullPath.StartsWith(Path.TrimEndingDirectorySeparator(oneDrive) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
        string files = count == 1 ? "1 fil" : $"{count:N0} filer";
        if (!Dialog.Confirm(
                $"Flytta {files} till papperskorgen?",
                $"{ByteSize.Format(total)} flyttas till papperskorgen och kan återställas därifrån. Minst en av de likadana filerna finns alltid kvar, och innehållet jämförs en gång till innan något flyttas."
                + (inCloud ? "\n\nNågra av filerna ligger i OneDrive. De tas även bort från OneDrive på dina andra enheter." : "")
                + "\n\nUtrymmet frigörs först när papperskorgen töms.",
                "Flytta till papperskorgen",
                DialogKind.Warning))
        {
            return;
        }

        IsBusy = true;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        int moved = 0;
        long movedBytes = 0;
        var problems = new List<RemoveResult>();
        bool cancelled = false;
        try
        {
            int handled = 0;
            foreach (var (group, keep, copies) in work)
            {
                foreach (var copy in copies)
                {
                    if (ct.IsCancellationRequested)
                    {
                        cancelled = true;
                        break;
                    }

                    StatusText = $"Flyttar {copy.Name}…";
                    var result = await Task.Run(() =>
                        DuplicateFinder.RemoveCopy(copy.FullPath, keep!.FullPath, ProtectedPaths.WhyProtected, ShellFiles.MoveToRecycleBin));
                    if (result.Problem is null)
                    {
                        moved++;
                        movedBytes += result.Bytes;
                        group.Remove(copy);
                        Log.Info($"Dubbletter: flyttade {copy.FullPath} till papperskorgen, behöll {keep!.FullPath}.");
                    }
                    else
                    {
                        problems.Add(result);
                        Log.Warning($"Dubbletter: {copy.FullPath} lämnades kvar: {result.Problem}");
                    }

                    Progress = 100.0 * ++handled / count;
                }

                if (group.Files.Count < 2)
                {
                    Groups.Remove(group);
                }

                if (cancelled)
                {
                    break;
                }
            }
        }
        finally
        {
            IsBusy = false;
            Progress = 0;
            _cts.Dispose();
            _cts = null;
            OnGroupsChanged();
        }

        StatusText = $"{(cancelled ? "Avbröts. " : "")}{(moved == 1 ? "1 fil" : $"{moved:N0} filer")} ({ByteSize.Format(movedBytes)}) flyttades till papperskorgen.";
        if (problems.Count > 0)
        {
            ListWindow.ShowList(
                problems.Count == 1 ? "1 fil lämnades kvar" : $"{problems.Count:N0} filer lämnades kvar",
                StatusText + " De här filerna rördes inte:",
                problems.Select(p => new ListItem(Path.GetFileName(p.Path), $"{p.Path}\n{p.Problem}", isChecked: false)).ToList());
        }
    }

    private void OnMarksChanged()
    {
        if (!_suspendRefresh)
        {
            OnPropertyChanged(nameof(MarkedText));
        }
    }

    private void OnGroupsChanged()
    {
        OnPropertyChanged(nameof(HasGroups));
        OnPropertyChanged(nameof(MarkedText));
    }
}
