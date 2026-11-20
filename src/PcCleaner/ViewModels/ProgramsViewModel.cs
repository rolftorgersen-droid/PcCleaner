using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Data;
using Microsoft.Win32;
using PcCleaner.Core;
using PcCleaner.Core.Programs;
using PcCleaner.Core.Storage;
using PcCleaner.Core.SystemTools;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Ett filter i listan över program.</summary>
public sealed record ProgramFilter(string Title, Func<InstalledProgram, bool> Matches)
{
    public override string ToString() => Title;
}

/// <summary>Sidan med överblick över installerade program.</summary>
public sealed class ProgramsViewModel : ObservableObject, ILoadOnDemand
{
    private const long LargeProgram = 500L * 1024 * 1024;

    private string _searchText = "";
    private InstalledProgram? _selectedProgram;
    private bool _isBusy;
    private bool _hasLoaded;
    private string _summaryText = "";
    private ProgramFilter _selectedFilter;

    public ProgramsViewModel()
    {
        Filters =
        [
            new ProgramFilter("Alla", _ => true),
            new ProgramFilter("Vanliga program", p => p.Kind == ProgramKind.Desktop),
            new ProgramFilter("Microsoft Store-appar", p => p.Kind == ProgramKind.Store),
            new ProgramFilter("Installerade senaste 30 dagarna", p => p.InstallDate >= DateTime.Today.AddDays(-30)),
            new ProgramFilter("Stora program (över 500 MB)", p => p.SizeBytes >= LargeProgram),
        ];
        _selectedFilter = Filters[0];

        ProgramsView = CollectionViewSource.GetDefaultView(Programs);
        ProgramsView.Filter = Matches;
        ProgramsView.SortDescriptions.Add(new SortDescription(nameof(InstalledProgram.Name), ListSortDirection.Ascending));

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        UninstallCommand = new AsyncRelayCommand(UninstallAsync, () => !IsBusy && SelectedProgram?.CanUninstall == true);
        OpenLocationCommand = new RelayCommand(OpenLocation, () => SelectedProgram?.HasInstallLocation == true);
        ExportCsvCommand = new RelayCommand(() => Export(pdf: false), () => !IsBusy && Programs.Count > 0);
        ExportPdfCommand = new RelayCommand(() => Export(pdf: true), () => !IsBusy && Programs.Count > 0);
        RestartAsAdminCommand = new RelayCommand(() => AdminActions.Restart(Title));
    }

    public string Title => "Program";

    public ObservableCollection<InstalledProgram> Programs { get; } = [];

    public ICollectionView ProgramsView { get; }

    public IReadOnlyList<ProgramFilter> Filters { get; }

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand UninstallCommand { get; }

    public RelayCommand OpenLocationCommand { get; }

    public RelayCommand ExportCsvCommand { get; }

    public RelayCommand ExportPdfCommand { get; }

    public RelayCommand RestartAsAdminCommand { get; }

    /// <summary>Utan administratörsbehörighet frågar Windows vid varje avinstallation.</summary>
    public bool ShowAdminBanner => !AdminHelper.IsRunningAsAdmin;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                RefreshView();
            }
        }
    }

    public ProgramFilter SelectedFilter
    {
        get => _selectedFilter;
        set
        {
            if (value is not null && SetProperty(ref _selectedFilter, value))
            {
                RefreshView();
            }
        }
    }

    public InstalledProgram? SelectedProgram
    {
        get => _selectedProgram;
        set => SetProperty(ref _selectedProgram, value);
    }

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

    /// <summary>Läser in listan första gången sidan visas.</summary>
    public void EnsureLoaded()
    {
        if (!_hasLoaded)
        {
            _hasLoaded = true;
            RefreshCommand.Execute(null);
        }
    }

    private async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var programs = await Task.Run(InstalledProgramProvider.GetAll);

            Programs.Clear();
            foreach (var program in programs)
            {
                Programs.Add(program);
            }

            UpdateSummary();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RefreshView()
    {
        ProgramsView.Refresh();
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var visible = ProgramsView.Cast<InstalledProgram>().ToList();
        long totalSize = visible.Sum(p => p.SizeBytes ?? 0);
        int store = visible.Count(p => p.Kind == ProgramKind.Store);
        string storeText = store > 0 ? $" (varav {store} Store-appar)" : "";
        string shown = visible.Count == Programs.Count ? "" : $" · visar {visible.Count} av {Programs.Count}";
        SummaryText = $"{visible.Count} program{storeText} · cirka {ByteSize.Format(totalSize)}{shown}";
    }

    private async Task UninstallAsync()
    {
        if (SelectedProgram is not { } program)
        {
            return;
        }

        bool confirmed = Dialog.Confirm(
            $"Avinstallera {program.Name}?",
            program.Kind == ProgramKind.Store
                ? "Appen tas bort för din användare."
                : "Programmets egen avinstallation startar och kan ställa egna frågor.",
            "Avinstallera");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        try
        {
            Log.Info($"Avinstallerar {program.Name} {program.Version}");
            if (program.Kind == ProgramKind.Store)
            {
                await StoreApps.UninstallAsync(program.PackageFullName!);
            }
            else
            {
                if (AppSettings.Current.CreateRestorePoint && AdminHelper.IsRunningAsAdmin)
                {
                    SummaryText = "Skapar återställningspunkt…";
                    var restore = await Task.Run(() => RestorePoint.TryCreate($"PcCleaner – före avinstallation av {program.Name}"));
                    SummaryText = restore.Message;
                }

                if (!await Uninstaller.RunAsync(program))
                {
                    Dialog.Show(
                        "Avinstallationen startade inte",
                        "Windows fick inte behörighet att starta avinstallationen. Välj Ja i Windows fråga, eller starta om PcCleaner som administratör.",
                        DialogKind.Info);
                    return;
                }

                // Vissa avinstallerare startar en kopia av sig själva och avslutas direkt,
                // så listan läses om en stund efteråt.
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
        finally
        {
            IsBusy = false;
        }

        await LoadAsync();

        bool stillInstalled = Programs.Any(p =>
            p.Kind == program.Kind &&
            string.Equals(p.Name, program.Name, StringComparison.OrdinalIgnoreCase) &&
            p.Version == program.Version);

        if (!stillInstalled && program.Kind == ProgramKind.Desktop && AppSettings.Current.ScanForLeftovers)
        {
            await OfferLeftoverCleanupAsync(program);
        }
    }

    /// <summary>Letar efter rester efter avinstallationen och låter användaren välja vad som tas bort.</summary>
    private async Task OfferLeftoverCleanupAsync(InstalledProgram program)
    {
        IsBusy = true;
        SummaryText = $"Letar efter rester efter {program.Name}…";
        IReadOnlyList<Leftover> leftovers;
        try
        {
            var remaining = Programs.ToList();
            leftovers = await Task.Run(() => LeftoverScanner.Find(program, remaining));
        }
        finally
        {
            IsBusy = false;
            UpdateSummary();
        }

        if (leftovers.Count == 0)
        {
            Dialog.Show($"{program.Name} är avinstallerat", "Inga rester hittades.", DialogKind.Success);
            return;
        }

        var items = leftovers
            .Select(l => new ListItem(
                l.DisplayPath,
                l.KindText,
                l.Kind == LeftoverKind.Folder ? ByteSize.Format(l.SizeBytes) : "",
                isChecked: true,
                tag: l))
            .ToList();

        var chosen = ListWindow.Choose(
            $"Rester efter {program.Name}",
            "Programmet är avinstallerat, men de här mapparna och registerposterna finns kvar. De har programmets namn och används inte av något annat installerat program. Mappar flyttas till papperskorgen.",
            items,
            "Ta bort valda",
            "Behåll");
        if (chosen.Count == 0)
        {
            return;
        }

        var failed = await Task.Run(() => LeftoverScanner.Remove(chosen.Select(c => (Leftover)c.Tag!)));
        if (failed.Count == 0)
        {
            Dialog.Show("Resterna är borttagna", $"{chosen.Count} rester togs bort.", DialogKind.Success);
        }
        else
        {
            string list = string.Join("\n", failed.Take(8).Select(f => "• " + f.DisplayPath));
            Dialog.Show(
                "Vissa rester kunde inte tas bort",
                $"{list}\n\nDe används just nu eller kräver administratörsbehörighet.",
                DialogKind.Warning);
        }
    }

    private void Export(bool pdf)
    {
        var dialog = new SaveFileDialog
        {
            Title = pdf ? "Spara programlistan som PDF" : "Spara programlistan som CSV",
            FileName = $"Program {Environment.MachineName} {DateTime.Now:yyyy-MM-dd}",
            DefaultExt = pdf ? ".pdf" : ".csv",
            Filter = pdf ? "PDF-fil (*.pdf)|*.pdf" : "CSV-fil för Excel (*.csv)|*.csv",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var programs = ProgramsView.Cast<InstalledProgram>().ToList();
        try
        {
            if (pdf)
            {
                ProgramExporter.SavePdf(programs, dialog.FileName);
            }
            else
            {
                ProgramExporter.SaveCsv(programs, dialog.FileName);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Exporten misslyckades", ex);
            Dialog.Show("Filen kunde inte sparas", ex.Message, DialogKind.Error);
            return;
        }

        if (Dialog.Confirm("Listan är sparad", $"{programs.Count} program sparades i\n{dialog.FileName}", "Öppna filen", DialogKind.Success, "Stäng"))
        {
            UpdateViewModel.OpenUrl(dialog.FileName);
        }
    }

    private void OpenLocation()
    {
        string? location = SelectedProgram?.InstallLocation?.Trim('"');
        if (location is null || !Directory.Exists(location))
        {
            Dialog.Show("Mappen hittades inte", "Installationsmappen finns inte längre på datorn.");
            return;
        }

        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{location}\"") { UseShellExecute = true });
    }

    private bool Matches(object item)
    {
        if (item is not InstalledProgram program || !SelectedFilter.Matches(program))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        string search = SearchText.Trim();
        return program.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) ||
               (program.Publisher?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false);
    }
}
