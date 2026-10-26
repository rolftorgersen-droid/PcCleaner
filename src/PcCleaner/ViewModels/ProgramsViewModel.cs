using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Data;
using PcCleaner.Core;
using PcCleaner.Core.Programs;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Sidan med överblick över installerade program.</summary>
public sealed class ProgramsViewModel : ObservableObject, ILoadOnDemand
{
    private string _searchText = "";
    private InstalledProgram? _selectedProgram;
    private bool _isBusy;
    private bool _hasLoaded;
    private string _summaryText = "";

    public ProgramsViewModel()
    {
        ProgramsView = CollectionViewSource.GetDefaultView(Programs);
        ProgramsView.Filter = Matches;
        ProgramsView.SortDescriptions.Add(new SortDescription(nameof(InstalledProgram.Name), ListSortDirection.Ascending));

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        UninstallCommand = new AsyncRelayCommand(UninstallAsync, () => !IsBusy && SelectedProgram?.CanUninstall == true);
        OpenLocationCommand = new RelayCommand(OpenLocation, () => SelectedProgram?.HasInstallLocation == true);
        RestartAsAdminCommand = new RelayCommand(() => AdminHelper.RestartAsAdmin(Title));
    }

    public string Title => "Program";

    public ObservableCollection<InstalledProgram> Programs { get; } = [];

    public ICollectionView ProgramsView { get; }

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand UninstallCommand { get; }

    public RelayCommand OpenLocationCommand { get; }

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
                ProgramsView.Refresh();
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

            long totalSize = programs.Sum(p => p.SizeBytes ?? 0);
            SummaryText = $"{programs.Count} installerade program · cirka {ByteSize.Format(totalSize)}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task UninstallAsync()
    {
        if (SelectedProgram is not { } program)
        {
            return;
        }

        bool confirmed = Dialog.Confirm(
            $"Avinstallera {program.Name}?",
            "Programmets egen avinstallation startar och kan ställa egna frågor.",
            "Avinstallera");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        try
        {
            if (!await Uninstaller.RunAsync(program))
            {
                return;
            }

            // Vissa avinstallerare startar en kopia av sig själva och avslutas direkt,
            // så listan läses om en stund efteråt.
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
        finally
        {
            IsBusy = false;
        }

        await LoadAsync();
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
        if (string.IsNullOrWhiteSpace(SearchText) || item is not InstalledProgram program)
        {
            return true;
        }

        string search = SearchText.Trim();
        return program.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) ||
               (program.Publisher?.Contains(search, StringComparison.CurrentCultureIgnoreCase) ?? false);
    }
}
