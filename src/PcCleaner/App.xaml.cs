using System.Windows;
using System.Windows.Threading;
using PcCleaner.Dialogs;

namespace PcCleaner;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnUnhandledException;
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Dialog.Show("Något gick fel", e.Exception.Message, DialogKind.Error);
    }
}
