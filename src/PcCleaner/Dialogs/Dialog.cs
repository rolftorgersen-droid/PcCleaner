using System.Windows;

namespace PcCleaner.Dialogs;

public enum DialogKind
{
    Info,
    Success,
    Warning,
    Error,
    Question,
}

/// <summary>Visar dialogrutor som ser ut som resten av programmet.</summary>
public static class Dialog
{
    /// <summary>Ett meddelande med en OK-knapp.</summary>
    public static void Show(string title, string message, DialogKind kind = DialogKind.Info) =>
        Open(new DialogWindow(title, message, kind, "OK", secondaryText: null));

    /// <summary>En fråga. Returnerar true om användaren valde <paramref name="confirmText"/>.</summary>
    public static bool Confirm(
        string title,
        string message,
        string confirmText,
        DialogKind kind = DialogKind.Question,
        string? cancelText = null) =>
        Open(new DialogWindow(title, message, kind, confirmText, cancelText ?? L.T("Avbryt", "Cancel"))) == true;

    private static bool? Open(DialogWindow window)
    {
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                    ?? Application.Current?.MainWindow;

        if (owner is not null && owner != window && owner.IsLoaded)
        {
            window.Owner = owner;
        }
        else
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return window.ShowDialog();
    }
}
