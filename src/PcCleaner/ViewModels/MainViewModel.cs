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

        NavigationItems =
        [
            new NavigationItem("Rensning", "", new CleanerViewModel()),
            new NavigationItem("Program", "", new ProgramsViewModel()),
            new NavigationItem("Autostart", "", new StartupViewModel()),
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
