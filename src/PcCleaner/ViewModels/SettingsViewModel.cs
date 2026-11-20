using System.Diagnostics;
using System.IO;
using PcCleaner.Core;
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

    public string HistoryText
    {
        get => _historyText;
        private set => SetProperty(ref _historyText, value);
    }

    public void EnsureLoaded() => HistoryText = CleanHistory.SummaryText;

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
