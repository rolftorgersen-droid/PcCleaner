using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using PcCleaner.Core;
using PcCleaner.Core.Startup;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Sidan med program som startar automatiskt.</summary>
public sealed class StartupViewModel : ObservableObject, ILoadOnDemand
{
    private StartupItemViewModel? _selectedItem;
    private bool _isBusy;
    private bool _hasLoaded;
    private string _summaryText = "";

    public StartupViewModel()
    {
        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        OpenLocationCommand = new RelayCommand(OpenLocation, () => SelectedItem?.Entry.FilePath is not null && SelectedItem?.IsBroken == false);
        RemoveCommand = new RelayCommand(Remove, () => !IsBusy && SelectedItem?.Entry.CanRemove == true);
        RestartAsAdminCommand = new RelayCommand(() => AdminActions.Restart(Pages.Startup));
        SearchWebCommand = new RelayCommand(SearchWeb, () => SelectedItem is not null);
    }

    /// <summary>Söker på postens namn och programfil på webben.</summary>
    public RelayCommand SearchWebCommand { get; }

    private void SearchWeb()
    {
        if (SelectedItem is not { } item)
        {
            return;
        }

        string file = item.Entry.FilePath is { } f ? " " + Path.GetFileName(f) : "";
        string query = Uri.EscapeDataString(L.T($"{item.Name}{file} autostart vad är det", $"{item.Name}{file} startup what is it"));
        Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={query}") { UseShellExecute = true });
    }

    public string Title => L.T("Autostart", "Startup");

    public ObservableCollection<StartupItemViewModel> Items { get; } = [];

    public AsyncRelayCommand RefreshCommand { get; }

    public RelayCommand OpenLocationCommand { get; }

    /// <summary>Tar bort en post vars program inte finns kvar.</summary>
    public RelayCommand RemoveCommand { get; }

    public RelayCommand RestartAsAdminCommand { get; }

    public bool ShowAdminBanner => !AdminHelper.IsRunningAsAdmin && Items.Any(i => i.Entry.IsMachineWide);

    public StartupItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set => SetProperty(ref _selectedItem, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

    /// <summary>Läser in listan första gången sidan visas.</summary>
    public void EnsureLoaded()
    {
        if (!_hasLoaded)
        {
            _hasLoaded = true;
            RefreshCommand.Execute(null);
        }
    }

    private async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            var entries = await Task.Run(StartupManager.GetAll);

            foreach (var item in Items)
            {
                item.PropertyChanged -= OnItemChanged;
            }

            Items.Clear();
            foreach (var entry in entries)
            {
                var item = new StartupItemViewModel(entry);
                item.PropertyChanged += OnItemChanged;
                Items.Add(item);
            }

            UpdateSummary();
            OnPropertyChanged(nameof(ShowAdminBanner));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StartupItemViewModel.IsEnabled))
        {
            UpdateSummary();
        }
    }

    private void UpdateSummary()
    {
        int enabled = Items.Count(i => i.IsEnabled);
        int broken = Items.Count(i => i.IsBroken);
        string brokenText = broken > 0 ? L.T($" · {broken} trasiga (programmet finns inte)", $" · {broken} broken (the program does not exist)") : "";
        int canDisable = Items.Count(i => i.IsEnabled && !i.IsBroken && i.Advice == StartupAdvice.CanDisable);
        string adviceText = canDisable > 0 ? L.T($" · {canDisable} påslagna kan stängas av utan att något slutar fungera", $" · {canDisable} that are on can be turned off without anything stopping working") : "";
        SummaryText = L.T($"{Items.Count} program i autostart · {enabled} aktiverade · {Items.Count - enabled} inaktiverade{brokenText}{adviceText}", $"{Items.Count} startup programs · {enabled} on · {Items.Count - enabled} off{brokenText}{adviceText}");
    }

    private void Remove()
    {
        if (SelectedItem is not { } item)
        {
            return;
        }

        if (!Dialog.Confirm(
                L.T($"Ta bort {item.Name}?", $"Remove {item.Name}?"),
                L.T($"Programmet som posten startar finns inte längre:\n{item.Command}\n\nPosten tas bort från {item.LocationText.ToLowerInvariant()}.", $"The program that this entry starts no longer exists:\n{item.Command}\n\nThe entry is removed from: {item.LocationText.ToLowerInvariant()}."),
                L.T("Ta bort", "Remove"),
                DialogKind.Warning))
        {
            return;
        }

        try
        {
            StartupManager.Remove(item.Entry);
            item.PropertyChanged -= OnItemChanged;
            Items.Remove(item);
            UpdateSummary();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            Dialog.Show(L.T("Behörighet saknas", "Permission required"), L.T("Posten kan bara tas bort när PcCleaner körs som administratör.", "The entry can only be removed when PcCleaner is run as administrator."), DialogKind.Warning);
        }
    }

    private void OpenLocation()
    {
        string? file = SelectedItem?.Entry.FilePath;
        if (file is null || !File.Exists(file))
        {
            Dialog.Show(L.T("Filen hittades inte", "The file was not found"), L.T("Programfilen finns inte längre på datorn.", "The program file no longer exists on this computer."));
            return;
        }

        // Öppnar Utforskaren med filen markerad.
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"") { UseShellExecute = true });
    }
}
