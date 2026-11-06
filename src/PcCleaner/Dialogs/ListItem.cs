using PcCleaner.Mvvm;

namespace PcCleaner.Dialogs;

/// <summary>En rad i <see cref="ListWindow"/>.</summary>
public sealed class ListItem : ObservableObject
{
    private bool _isChecked;

    public ListItem(string text, string detail = "", string side = "", bool isChecked = true, object? tag = null)
    {
        Text = text;
        Detail = detail;
        Side = side;
        _isChecked = isChecked;
        Tag = tag;
    }

    public string Text { get; }

    /// <summary>Mindre text under raden, t.ex. en sökväg.</summary>
    public string Detail { get; }

    /// <summary>Text till höger, t.ex. en storlek.</summary>
    public string Side { get; }

    public bool HasDetail => Detail.Length > 0;

    public object? Tag { get; }

    public bool IsChecked
    {
        get => _isChecked;
        set => SetProperty(ref _isChecked, value);
    }
}
