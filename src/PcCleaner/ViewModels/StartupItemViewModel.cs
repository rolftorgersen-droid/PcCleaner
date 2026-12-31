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
        Info = StartupKnowledge.Lookup(entry);
    }

    /// <summary>Vad posten är och vad PcCleaner råder (Core/Startup/StartupKnowledge.cs), null om okänd.</summary>
    public StartupInfo? Info { get; }

    public StartupAdvice Advice => IsBroken ? StartupAdvice.CanDisable : Info?.Advice ?? StartupAdvice.Unknown;

    /// <summary>Kort etikett i listan.</summary>
    public string AdviceText => IsBroken ? L.T("Kan tas bort", "Can be removed") : Advice switch
    {
        StartupAdvice.CanDisable => L.T("Kan stängas av", "Can be turned off"),
        StartupAdvice.Optional => L.T("Valfritt", "Optional"),
        StartupAdvice.Keep => L.T("Låt vara", "Leave on"),
        _ => L.T("Okänd", "Unknown"),
    };

    /// <summary>Längre förklaring under listan när posten är markerad.</summary>
    public string ExplanationTitle => Info is { } i ? $"{Name} – {i.Title}" : Name;

    public string ExplanationText => IsBroken
        ? L.T("Programmet som posten pekar på finns inte längre på datorn, så den gör ingenting. Den kan tas bort med knappen Ta bort.", "The program this entry points to is no longer on the computer, so it does nothing. It can be removed with the Remove button.")
        : Info is { } info
            ? info.Explanation + Advice switch
            {
                StartupAdvice.CanDisable => L.T(" Du kan stänga av den – programmet fungerar ändå, det startar bara när du öppnar det.", " You can turn it off – the program still works, it just starts when you open it."),
                StartupAdvice.Keep => L.T(" Råd: låt den vara på.", " Advice: leave it on."),
                _ => "",
            }
            : L.T("PcCleaner känner inte igen den här posten. Sök på namnet för att se vad det är – och låt den vara på om du är osäker. Avstängda poster kan alltid slås på igen.", "PcCleaner does not recognize this entry. Search for the name to see what it is – and leave it on if you are unsure. Entries you turn off can always be turned on again.");

    public StartupEntry Entry { get; }

    public string Name => Entry.Name;

    public string Publisher => Entry.Publisher ?? "";

    public string Command => Entry.Command;

    public string LocationText => Entry.LocationText;

    public bool IsBroken => Entry.IsBroken;

    /// <summary>Poster för alla användare kan bara ändras som administratör, och principstyrda inte alls.</summary>
    public bool CanChange => !Entry.IsLocked && (!Entry.IsMachineWide || AdminHelper.IsRunningAsAdmin);

    public string StatusText => IsEnabled ? L.T("Aktiverad", "On") : L.T("Inaktiverad", "Off");

    public string? ToolTipText => Entry.IsLocked
        ? L.T("Styrs av en administratör eller princip och kan inte ändras här.", "Controlled by an administrator or policy and cannot be changed here.")
        : Entry.IsBroken ? L.T("Programfilen finns inte längre. Posten kan tas bort.", "The program file no longer exists. The entry can be removed.") : null;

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
                    L.T("Behörighet saknas", "Permission required"),
                    Entry.Source == StartupSource.ScheduledTask
                        ? L.T($"Den schemalagda uppgiften {Name} skapades av en administratör och kan bara ändras när PcCleaner körs som administratör.", $"The scheduled task {Name} was created by an administrator and can only be changed when PcCleaner is run as administrator.")
                        : L.T($"{Name} gäller alla användare och kan bara ändras när PcCleaner körs som administratör.", $"{Name} applies to all users and can only be changed when PcCleaner is run as administrator."),
                    DialogKind.Warning);
                RevertToggle();
            }
            catch (Exception ex)
            {
                Log.Error($"Autostart kunde inte ändras för {Name}", ex);
                Dialog.Show(L.T("Det gick inte att ändra", "Could not make the change"), ex.Message, DialogKind.Error);
                RevertToggle();
            }
        }
    }

    // Reglaget har redan flyttats i gränssnittet; flytta tillbaka det när bindningen är klar.
    private void RevertToggle() =>
        Application.Current.Dispatcher.BeginInvoke(() => OnPropertyChanged(nameof(IsEnabled)));
}
