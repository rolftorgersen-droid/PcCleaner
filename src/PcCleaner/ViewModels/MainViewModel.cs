using PcCleaner.Core;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>En sida som läser in sitt innehåll först när den visas.</summary>
public interface ILoadOnDemand
{
    void EnsureLoaded();
}

/// <summary>Ett val i menyn till vänster.</summary>
public sealed record NavigationItem(string Title, string Glyph, object Page);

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
            new NavigationItem("Översikt", "\uE80F", new OverviewViewModel(Navigate, updates)),
            new NavigationItem("Rensning", "\uE74D", new CleanerViewModel()),
            new NavigationItem("Diskanalys", "\uEDA2", new DiskAnalysisViewModel()),
            new NavigationItem("Dubbletter", "\uE8C8", new DuplicatesViewModel()),
            new NavigationItem("Program", "\uE71D", new ProgramsViewModel()),
            new NavigationItem("Uppdateringar", "\uE777", updates),
            new NavigationItem("Autostart", "\uE7E8", new StartupViewModel()),
        ];

        FooterItems =
        [
            new NavigationItem("Inställningar", "", new SettingsViewModel(Update)),
            new NavigationItem("Om PcCleaner", "", new AboutViewModel()),
        ];

        // Efter en omstart som administratör öppnas samma sida som innan.
        string[] args = Environment.GetCommandLineArgs();
        int pageArg = Array.IndexOf(args, AdminHelper.PageArgument);
        string? startPage = pageArg >= 0 && pageArg + 1 < args.Length ? args[pageArg + 1] : null;

        _selectedItem = AllItems.FirstOrDefault(i => i.Title == startPage) ?? NavigationItems[0];
        (_selectedItem.Page as ILoadOnDemand)?.EnsureLoaded();
    }

    public IReadOnlyList<NavigationItem> NavigationItems { get; }

    /// <summary>Byter sida, t.ex. från ett förslag på översikten.</summary>
    public void Navigate(string title)
    {
        if (AllItems.FirstOrDefault(i => i.Title == title) is { } item)
        {
            SelectedItem = item;
        }
    }

    /// <summary>Menyval längst ner: Inställningar och Om.</summary>
    public IReadOnlyList<NavigationItem> FooterItems { get; }

    private IEnumerable<NavigationItem> AllItems => NavigationItems.Concat(FooterItems);

    public UpdateViewModel Update { get; }

    public string WindowTitle { get; } =
        $"PcCleaner {AppInfo.Version}{(AdminHelper.IsRunningAsAdmin ? " (administratör)" : "")}";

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
