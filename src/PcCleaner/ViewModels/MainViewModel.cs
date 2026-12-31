using PcCleaner.Core;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>
/// Fasta nycklar för sidorna. De används för att hoppa mellan sidor och för --page när PcCleaner startar om som
/// administratör, och är därför samma oavsett språk. Rubriken som visas finns i <see cref="NavigationItem.Title"/>.
/// </summary>
public static class Pages
{
    public const string Overview = "Översikt";
    public const string Cleaning = "Rensning";
    public const string DiskAnalysis = "Diskanalys";
    public const string Duplicates = "Dubbletter";
    public const string Programs = "Program";
    public const string Updates = "Uppdateringar";
    public const string Startup = "Autostart";
    public const string Settings = "Inställningar";
    public const string About = "Om PcCleaner";
}

/// <summary>En sida som läser in sitt innehåll först när den visas.</summary>
public interface ILoadOnDemand
{
    void EnsureLoaded();
}

/// <summary>Ett val i menyn till vänster.</summary>
public sealed record NavigationItem(string Key, string Title, string Glyph, object Page);

/// <summary>Huvudfönstret: menyn, uppdateringsraden och den sida som visas.</summary>
public sealed class MainViewModel : ObservableObject
{
    private NavigationItem _selectedItem;

    public MainViewModel()
    {
        Update = new UpdateViewModel();
        var updates = new UpdatesViewModel();

        NavigationItems =
        [
            new NavigationItem(Pages.Overview, L.T("Översikt", "Overview"), "\uE80F", new OverviewViewModel(Navigate, updates)),
            new NavigationItem(Pages.Cleaning, L.T("Rensning", "Cleanup"), "\uE74D", new CleanerViewModel()),
            new NavigationItem(Pages.DiskAnalysis, L.T("Diskanalys", "Disk analysis"), "\uEDA2", new DiskAnalysisViewModel()),
            new NavigationItem(Pages.Duplicates, L.T("Dubbletter", "Duplicates"), "\uE8C8", new DuplicatesViewModel()),
            new NavigationItem(Pages.Programs, L.T("Program", "Programs"), "\uE71D", new ProgramsViewModel()),
            new NavigationItem(Pages.Updates, L.T("Uppdateringar", "Updates"), "\uE777", updates),
            new NavigationItem(Pages.Startup, L.T("Autostart", "Startup"), "\uE7E8", new StartupViewModel()),
        ];

        FooterItems =
        [
            new NavigationItem(Pages.Settings, L.T("Inställningar", "Settings"), "", new SettingsViewModel(Update)),
            new NavigationItem(Pages.About, L.T("Om PcCleaner", "About PcCleaner"), "", new AboutViewModel()),
        ];

        // Efter en omstart som administratör öppnas samma sida som innan.
        string[] args = Environment.GetCommandLineArgs();
        int pageArg = Array.IndexOf(args, AdminHelper.PageArgument);
        string? startPage = pageArg >= 0 && pageArg + 1 < args.Length ? args[pageArg + 1] : null;

        _selectedItem = AllItems.FirstOrDefault(i => i.Key == startPage) ?? NavigationItems[0];
        (_selectedItem.Page as ILoadOnDemand)?.EnsureLoaded();
    }

    public IReadOnlyList<NavigationItem> NavigationItems { get; }

    /// <summary>Byter sida, t.ex. från ett förslag på översikten.</summary>
    public void Navigate(string key)
    {
        if (AllItems.FirstOrDefault(i => i.Key == key) is { } item)
        {
            SelectedItem = item;
        }
    }

    /// <summary>Menyval längst ner: Inställningar och Om.</summary>
    public IReadOnlyList<NavigationItem> FooterItems { get; }

    private IEnumerable<NavigationItem> AllItems => NavigationItems.Concat(FooterItems);

    public UpdateViewModel Update { get; }

    public string WindowTitle { get; } =
        L.T($"PcCleaner {AppInfo.Version}{(AdminHelper.IsRunningAsAdmin ? " (administratör)" : "")}", $"PcCleaner {AppInfo.Version}{(AdminHelper.IsRunningAsAdmin ? " (administrator)" : "")}");

    /// <summary>T.ex. "Version 1.0.0".</summary>
    public string VersionText { get; } = $"Version {AppInfo.Version}";

    public NavigationItem SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (value is not null && SetProperty(ref _selectedItem, value))
            {
                (value.Page as ILoadOnDemand)?.EnsureLoaded();
                OnPropertyChanged(nameof(SelectedNavigationItem));
                OnPropertyChanged(nameof(SelectedFooterItem));
            }
        }
    }

    /// <summary>Markeringen i huvudmenyn (null när ett val längst ner är valt).</summary>
    public NavigationItem? SelectedNavigationItem
    {
        get => NavigationItems.Contains(_selectedItem) ? _selectedItem : null;
        set
        {
            if (value is not null)
            {
                SelectedItem = value;
            }
        }
    }

    /// <summary>Markeringen bland valen längst ner.</summary>
    public NavigationItem? SelectedFooterItem
    {
        get => FooterItems.Contains(_selectedItem) ? _selectedItem : null;
        set
        {
            if (value is not null)
            {
                SelectedItem = value;
            }
        }
    }
}
