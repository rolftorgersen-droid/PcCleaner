using System.Security;
using System.Windows;
using PcCleaner.Core;
using PcCleaner.Core.Startup;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>En rad i autostartlistan. Reglaget sparas direkt när det ändras.</summary>
public sealed class StartupItemViewModel : ObservableObject
{
    private bool _isEnabled;

    public StartupItemViewModel(StartupEntry entry)
    {
        Entry = entry;
        _isEnabled = entry.IsEnabled;
    }

    public StartupEntry Entry { get; }

    public string Name => Entry.Name;

    public string Publisher => Entry.Publisher ?? "";

    public string Command => Entry.Command;

    public string LocationText => Entry.LocationText;

    /// <summary>Poster för alla användare kan bara ändras som administratör.</summary>
    public bool CanChange => !Entry.IsMachineWide || AdminHelper.IsRunningAsAdmin;

    public string StatusText => IsEnabled ? "Aktiverad" : "Inaktiverad";

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (value == _isEnabled)
            {
                return;
            }

            try
            {
                StartupManager.SetEnabled(Entry, value);
                _isEnabled = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusText));
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
            {
                Dialog.Show(
                    "Behörighet saknas",
                    $"{Name} gäller alla användare och kan bara ändras när PcCleaner körs som administratör.",
                    DialogKind.Warning);

                // Reglaget har redan flyttats i gränssnittet; flytta tillbaka det när bindningen är klar.
                Application.Current.Dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(IsEnabled)));
            }
        }
    }
}
