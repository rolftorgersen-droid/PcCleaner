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

/// <summary>Huvudfönstret: menyn och den sida som visas.</summary>
public sealed class MainViewModel : ObservableObject
{
    private NavigationItem _selectedItem;

    public MainViewModel()
    {
        NavigationItems =
        [
            new NavigationItem("Rensning", "\uE74D", new CleanerViewModel()),
            new NavigationItem("Program", "\uE71D", new ProgramsViewModel()),
            new NavigationItem("Autostart", "\uE7E8", new StartupViewModel()),
        ];

        // Efter en omstart som administratör öppnas samma sida som innan.
        string[] args = Environment.GetCommandLineArgs();
        int pageArg = Array.IndexOf(args, AdminHelper.PageArgument);
        string? startPage = pageArg >= 0 && pageArg + 1 < args.Length ? args[pageArg + 1] : null;

        _selectedItem = NavigationItems.FirstOrDefault(i => i.Title == startPage) ?? NavigationItems[0];
        (_selectedItem.Page as ILoadOnDemand)?.EnsureLoaded();
    }

    public IReadOnlyList<NavigationItem> NavigationItems { get; }

    public NavigationItem SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (value is not null && SetProperty(ref _selectedItem, value))
            {
                (value.Page as ILoadOnDemand)?.EnsureLoaded();
            }
        }
    }
}
