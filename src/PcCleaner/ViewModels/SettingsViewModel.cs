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

    public string Title => "Inställningar";

    public UpdateViewModel Update { get; }

    public RelayCommand ClearHistoryCommand { get; }

    public RelayCommand OpenLogFolderCommand { get; }

    public RelayCommand OpenDataFolderCommand { get; }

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
                Dialog.Show("Det gick inte", ex.Message, DialogKind.Warning);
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
        string lastText = last is { } d ? $" Senast: {d:yyyy-MM-dd HH:mm}." : "";
        AutoCleanText = _autoCleanWeekly
            ? "Varje söndag kl. 12 – eller nästa gång datorn är på. Tar bort tillfälliga filer och cache, precis som Snabbrensa. Papperskorgen, Hämtade filer och dina egna filer rörs aldrig, och program som är igång hoppas över." + lastText
            : "Av. Slå på så hålls datorn ren utan att du behöver tänka på det." + lastText;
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
        if (Dialog.Confirm("Nollställ historiken?", "Uppgiften om hur mycket som har frigjorts tas bort. Inga filer påverkas.", "Nollställ"))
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
