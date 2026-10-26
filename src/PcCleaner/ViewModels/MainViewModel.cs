using PcCleaner.Core;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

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
            new NavigationItem("Rensning", "", new CleanerViewModel()),
            new NavigationItem("Program", "", new ProgramsViewModel()),
        ];

        // Efter en omstart som administratör öppnas samma sida som innan.
        string[] args = Environment.GetCommandLineArgs();
        int pageArg = Array.IndexOf(args, AdminHelper.PageArgument);
        string? startPage = pageArg >= 0 && pageArg + 1 < args.Length ? args[pageArg + 1] : null;

        _selectedItem = NavigationItems.FirstOrDefault(i => i.Title == startPage) ?? NavigationItems[0];
        if (_selectedItem.Page is ProgramsViewModel programs)
        {
            programs.EnsureLoaded();
        }
    }

    public IReadOnlyList<NavigationItem> NavigationItems { get; }

    public NavigationItem SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (value is not null && SetProperty(ref _selectedItem, value) && value.Page is ProgramsViewModel programs)
            {
                programs.EnsureLoaded();
            }
        }
    }
}
