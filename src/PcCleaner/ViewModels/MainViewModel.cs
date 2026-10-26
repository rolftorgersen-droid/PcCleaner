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
        _selectedItem = NavigationItems[0];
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
