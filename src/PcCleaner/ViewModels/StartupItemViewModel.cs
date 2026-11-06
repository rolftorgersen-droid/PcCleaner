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

    public bool IsBroken => Entry.IsBroken;

    /// <summary>Poster för alla användare kan bara ändras som administratör, och principstyrda inte alls.</summary>
    public bool CanChange => !Entry.IsLocked && (!Entry.IsMachineWide || AdminHelper.IsRunningAsAdmin);

    public string StatusText => IsEnabled ? "Aktiverad" : "Inaktiverad";

    public string? ToolTipText => Entry.IsLocked
        ? "Styrs av en administratör eller princip och kan inte ändras här."
        : Entry.IsBroken ? "Programfilen finns inte längre. Posten kan tas bort." : null;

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
                    Entry.Source == StartupSource.ScheduledTask
                        ? $"Den schemalagda uppgiften {Name} skapades av en administratör och kan bara ändras när PcCleaner körs som administratör."
                        : $"{Name} gäller alla användare och kan bara ändras när PcCleaner körs som administratör.",
                    DialogKind.Warning);
                RevertToggle();
            }
            catch (Exception ex)
            {
                Log.Error($"Autostart kunde inte ändras för {Name}", ex);
                Dialog.Show("Det gick inte att ändra", ex.Message, DialogKind.Error);
                RevertToggle();
            }
        }
    }

    // Reglaget har redan flyttats i gränssnittet; flytta tillbaka det när bindningen är klar.
    private void RevertToggle() =>
        Application.Current.Dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(IsEnabled)));
}
