using System.Windows;

namespace PcCleaner.Dialogs;

/// <summary>
/// Fönster med en lista, t.ex. detaljer om en rensningskategori eller rester efter
/// en avinstallation. Med kryssrutor kan användaren välja rader.
/// </summary>
public partial class ListWindow : Window
{
    private readonly IReadOnlyList<ListItem> _items;

    private ListWindow(string title, string message, IReadOnlyList<ListItem> items, bool checkable, string primaryText, string? secondaryText, string emptyText)
    {
        InitializeComponent();

        _items = items;
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        Items.ItemsSource = items;

        // Kryssrutornas synlighet läses från listans Tag (se XAML).
        Items.Tag = checkable ? Visibility.Visible : Visibility.Collapsed;
        SelectButtons.Visibility = checkable && items.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

        if (items.Count == 0)
        {
            EmptyText.Text = emptyText;
            EmptyText.Visibility = Visibility.Visible;
            Items.Visibility = Visibility.Collapsed;
        }

        PrimaryButton.Content = primaryText;
        if (secondaryText is null)
        {
            SecondaryButton.Visibility = Visibility.Collapsed;
            PrimaryButton.Margin = new Thickness(0);
            PrimaryButton.IsCancel = true;
        }
        else
        {
            SecondaryButton.Content = secondaryText;
        }
    }

    /// <summary>Visar en lista att läsa, med en Stäng-knapp.</summary>
    public static void ShowList(string title, string message, IReadOnlyList<ListItem> items, string? emptyText = null)
    {
        var window = new ListWindow(title, message, items, checkable: false, L.T("Stäng", "Close"), null, emptyText ?? L.T("Inget att visa.", "Nothing to show."));
        Open(window);
    }

    /// <summary>
    /// Visar en lista med kryssrutor. Returnerar de valda raderna, eller en tom lista
    /// om användaren avbröt.
    /// </summary>
    public static IReadOnlyList<ListItem> Choose(string title, string message, IReadOnlyList<ListItem> items, string primaryText, string? secondaryText = null)
    {
        var window = new ListWindow(title, message, items, checkable: true, primaryText, secondaryText ?? L.T("Avbryt", "Cancel"), L.T("Inget att visa.", "Nothing to show."));
        return Open(window) == true ? items.Where(i => i.IsChecked).ToList() : [];
    }

    private static bool? Open(Window window)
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

    private void OnPrimary(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnSecondary(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnSelectAll(object sender, RoutedEventArgs e) => SetAll(true);

    private void OnSelectNone(object sender, RoutedEventArgs e) => SetAll(false);

    private void SetAll(bool value)
    {
        foreach (var item in _items)
        {
            item.IsChecked = value;
        }
    }
}
