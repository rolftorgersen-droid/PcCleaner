using System.Windows.Controls;
using System.Windows.Input;
using PcCleaner.ViewModels;

namespace PcCleaner.Views;

public partial class DiskAnalysisView : UserControl
{
    public DiskAnalysisView()
    {
        InitializeComponent();
    }

    private DiskAnalysisViewModel? ViewModel => DataContext as DiskAnalysisViewModel;

    // Dubbelklick eller Enter öppnar mappen; Backsteg går upp en nivå.
    private void OnDoubleClick(object sender, MouseButtonEventArgs e) => ViewModel?.OpenSelected();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            vm.OpenSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Back && vm.UpCommand.CanExecute(null))
        {
            vm.UpCommand.Execute(null);
            e.Handled = true;
        }
    }
}
