using System.Windows;
using System.Windows.Controls;

namespace PcCleaner.Views;

/// <summary>Gul ruta som erbjuder omstart som administratör.</summary>
public partial class AdminBanner : UserControl
{
    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(AdminBanner), new PropertyMetadata(""));

    public AdminBanner()
    {
        InitializeComponent();
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }
}
