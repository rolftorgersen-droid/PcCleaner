using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PcCleaner.Dialogs;

/// <summary>Dialogruta i programmets eget utseende. Används via <see cref="Dialog"/>.</summary>
public partial class DialogWindow : Window
{
    internal DialogWindow(string title, string message, DialogKind kind, string primaryText, string? secondaryText)
    {
        InitializeComponent();

        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        PrimaryButton.Content = primaryText;

        if (secondaryText is null)
        {
            // Bara en knapp: Esc stänger dialogen via den.
            SecondaryButton.Visibility = Visibility.Collapsed;
            PrimaryButton.Margin = new Thickness(0);
            PrimaryButton.IsCancel = true;
        }
        else
        {
            SecondaryButton.Content = secondaryText;
        }

        var (glyph, foreground, background) = Appearance(kind);
        IconGlyph.Text = glyph;
        IconGlyph.Foreground = foreground;
        IconCircle.Background = background;

        // Varningar och fel ska inte bekräftas av misstag med Enter.
        if (kind is DialogKind.Warning or DialogKind.Error && secondaryText is not null)
        {
            PrimaryButton.IsDefault = false;
            Loaded += (_, _) => SecondaryButton.Focus();
        }
        else
        {
            Loaded += (_, _) => PrimaryButton.Focus();
        }
    }

    private static (string Glyph, Brush Foreground, Brush Background) Appearance(DialogKind kind) => kind switch
    {
        DialogKind.Success => ("\uE73E", Brush("#15803D"), Brush("#DCFCE7")),
        DialogKind.Warning => ("\uE7BA", Brush("#B45309"), Brush("#FEF3C7")),
        DialogKind.Error => ("\uE711", Brush("#B91C1C"), Brush("#FEE2E2")),
        DialogKind.Question => ("\uE9CE", Brush("#1D4ED8"), Brush("#DBEAFE")),
        _ => ("\uE946", Brush("#1D4ED8"), Brush("#DBEAFE")),
    };

    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    private void OnPrimary(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnSecondary(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }
}
