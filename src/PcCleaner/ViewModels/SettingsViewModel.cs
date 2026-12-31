using System.Diagnostics;
using System.IO;
using PcCleaner.Core;
using PcCleaner.Core.Cleaning;
using PcCleaner.Core.Storage;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Sidan Inställningar.</summary>
public sealed class SettingsViewModel : ObservableObject, ILoadOnDemand
{
    private string _historyText = "";

    public SettingsViewModel(UpdateViewModel update)
    {
        Update = update;
        ClearHistoryCommand = new RelayCommand(ClearHistory);
        OpenLogFolderCommand = new RelayCommand(() => OpenFolder(Log.Folder));
        OpenDataFolderCommand = new RelayCommand(() => OpenFolder(AppInfo.DataFolder));
    }

    public string Title => L.T("Inställningar", "Settings");

    public UpdateViewModel Update { get; }

    public RelayCommand ClearHistoryCommand { get; }

    public RelayCommand OpenLogFolderCommand { get; }

    public RelayCommand OpenDataFolderCommand { get; }

    public bool IsSwedish
    {
        get => !L.IsEnglish;
        set => ChangeLanguage(value, L.Swedish);
    }

    public bool IsEnglish
    {
        get => L.IsEnglish;
        set => ChangeLanguage(value, L.English);
    }

    /// <summary>Sparar valt språk och startar om PcCleaner, eftersom språket läses in vid start.</summary>
    private void ChangeLanguage(bool selected, string language)
    {
        if (!selected || language == L.Language)
        {
            return;
        }

        // Frågan ställs på båda språken: den som byter kanske inte förstår det nuvarande.
        if (Dialog.Confirm(
                "Byt språk / Change language",
                "PcCleaner behöver starta om för att byta språk. Vänta med det om en rensning eller uppdatering pågår.\n\nPcCleaner needs to restart to change the language. Wait if a cleaning or an update is in progress.",
                "Starta om / Restart",
                DialogKind.Question,
                "Avbryt / Cancel"))
        {
            AppSettings.Current.Language = language;
            AppSettings.Current.Save();
            try
            {
                if (Environment.ProcessPath is { } exe)
                {
                    Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                }

                System.Windows.Application.Current.Shutdown();
                return;
            }
            catch (Exception ex)
            {
                Log.Error("Omstarten för att byta språk misslyckades", ex);
                Dialog.Show("Byt språk / Change language", "Starta PcCleaner igen för att byta språk.\n\nStart PcCleaner again to change the language.");
            }
        }

        // Språket gäller först efter omstart: visa det som används nu.
        System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
        {
            OnPropertyChanged(nameof(IsSwedish));
            OnPropertyChanged(nameof(IsEnglish));
        });
    }

    public bool CheckForUpdates
    {
        get => AppSettings.Current.CheckForUpdates;
        set => Change(() => AppSettings.Current.CheckForUpdates = value);
    }

    public bool WarnWhenProgramsRunning
    {
        get => AppSettings.Current.WarnWhenProgramsRunning;
        set => Change(() => AppSettings.Current.WarnWhenProgramsRunning = value);
    }

    public bool CreateRestorePoint
    {
        get => AppSettings.Current.CreateRestorePoint;
        set => Change(() => AppSettings.Current.CreateRestorePoint = value);
    }

    public bool ScanForLeftovers
    {
        get => AppSettings.Current.ScanForLeftovers;
        set => Change(() => AppSettings.Current.ScanForLeftovers = value);
    }

    private bool _autoCleanWeekly;
    private string _autoCleanText = "";

    /// <summary>Automatisk rensning en gång i veckan via Windows Schemaläggaren (Core/Cleaning/AutoClean.cs).</summary>
    public bool AutoCleanWeekly
    {
        get => _autoCleanWeekly;
        set
        {
            if (value == _autoCleanWeekly)
            {
                return;
            }

            try
            {
                AutoClean.Schedule(value);
                _autoCleanWeekly = value;
            }
            catch (Exception ex)
            {
                Log.Error("Veckorensningen kunde inte ändras", ex);
                Dialog.Show(L.T("Det gick inte", "It did not work"), ex.Message, DialogKind.Warning);
            }

            OnPropertyChanged();
            UpdateAutoCleanText();
        }
    }

    public string AutoCleanText
    {
        get => _autoCleanText;
        private set => SetProperty(ref _autoCleanText, value);
    }

    private void UpdateAutoCleanText()
    {
        var last = AppSettings.Current.LastAutoClean;
        string lastText = last is { } d ? L.T($" Senast: {d:yyyy-MM-dd HH:mm}.", $" Latest: {d:yyyy-MM-dd HH:mm}.") : "";
        AutoCleanText = _autoCleanWeekly
            ? L.T("Varje söndag kl. 12 – eller nästa gång datorn är på. Tar bort tillfälliga filer och cache, precis som Snabbrensa. Papperskorgen, Hämtade filer och dina egna filer rörs aldrig, och program som är igång hoppas över.", "Every Sunday at 12 noon – or the next time the computer is on. Deletes temporary files and cache, just like Quick clean. The Recycle Bin, Downloads and your own files are never touched, and programs that are running are skipped.") + lastText
            : L.T("Av. Slå på så hålls datorn ren utan att du behöver tänka på det.", "Off. Turn it on to keep the computer clean without having to think about it.") + lastText;
    }

    public string HistoryText
    {
        get => _historyText;
        private set => SetProperty(ref _historyText, value);
    }

    public void EnsureLoaded()
    {
        HistoryText = CleanHistory.SummaryText;
        // Läs av Schemaläggaren – uppgiften kan ha tagits bort utanför PcCleaner.
        _autoCleanWeekly = AutoClean.IsScheduled();
        OnPropertyChanged(nameof(AutoCleanWeekly));
        UpdateAutoCleanText();
    }

    private void Change(Action apply, [System.Runtime.CompilerServices.CallerMemberName] string? property = null)
    {
        apply();
        AppSettings.Current.Save();
        OnPropertyChanged(property);
    }

    private void ClearHistory()
    {
        if (Dialog.Confirm(L.T("Nollställ historiken?", "Reset the history?"), L.T("Uppgiften om hur mycket som har frigjorts tas bort. Inga filer påverkas.", "The record of how much has been freed is deleted. No files are affected."), L.T("Nollställ", "Reset")))
        {
            CleanHistory.Clear();
            HistoryText = CleanHistory.SummaryText;
        }
    }

    private static void OpenFolder(string folder)
    {
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
    }
}
