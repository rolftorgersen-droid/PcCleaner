using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Ett förslag på översiktssidan, t.ex. "12 program startar automatiskt".</summary>
public sealed class Recommendation
{
    public Recommendation(string glyph, string title, string detail, string actionText, Action action, bool isWarning = false)
    {
        Glyph = glyph;
        Title = title;
        Detail = detail;
        ActionText = actionText;
        ActionCommand = new RelayCommand(action);
        IsWarning = isWarning;
    }

    public string Glyph { get; }

    public string Title { get; }

    public string Detail { get; }

    public string ActionText { get; }

    public RelayCommand ActionCommand { get; }

    public bool IsWarning { get; }
}
