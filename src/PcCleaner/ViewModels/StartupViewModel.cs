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
        RestartAsAdminCommand = new RelayCommand(() => AdminActions.Restart(Title));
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
        string query = Uri.EscapeDataString($"{item.Name}{file} autostart vad är det");
        Process.Start(new ProcessStartInfo($"https://www.google.com/search?q={query}") { UseShellExecute = true });
    }

    public string Title => "Autostart";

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
        string brokenText = broken > 0 ? $" · {broken} trasiga (programmet finns inte)" : "";
        int canDisable = Items.Count(i => i.IsEnabled && !i.IsBroken && i.Advice == StartupAdvice.CanDisable);
        string adviceText = canDisable > 0 ? $" · {canDisable} påslagna kan stängas av utan att något slutar fungera" : "";
        SummaryText = $"{Items.Count} program i autostart · {enabled} aktiverade · {Items.Count - enabled} inaktiverade{brokenText}{adviceText}";
    }

    private void Remove()
    {
        if (SelectedItem is not { } item)
        {
            return;
        }

        if (!Dialog.Confirm(
                $"Ta bort {item.Name}?",
                $"Programmet som posten startar finns inte längre:\n{item.Command}\n\nPosten tas bort från {item.LocationText.ToLowerInvariant()}.",
                "Ta bort",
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
            Dialog.Show("Behörighet saknas", "Posten kan bara tas bort när PcCleaner körs som administratör.", DialogKind.Warning);
        }
    }

    private void OpenLocation()
    {
        string? file = SelectedItem?.Entry.FilePath;
        if (file is null || !File.Exists(file))
        {
            Dialog.Show("Filen hittades inte", "Programfilen finns inte längre på datorn.");
            return;
        }

        // Öppnar Utforskaren med filen markerad.
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"") { UseShellExecute = true });
    }
}
