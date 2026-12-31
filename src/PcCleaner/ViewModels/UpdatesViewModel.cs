using System.Collections.ObjectModel;
using PcCleaner.Core;
using PcCleaner.Core.Programs;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Sidan Programuppdateringar: nyare versioner av installerade program via winget.</summary>
public sealed class UpdatesViewModel : ObservableObject, ILoadOnDemand
{
    private bool _isBusy;
    private bool _hasLoaded;
    private bool _isLoaded;
    private string _summaryText = "";
    private CancellationTokenSource? _cts;

    public UpdatesViewModel()
    {
        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        UpdateSelectedCommand = new AsyncRelayCommand(() => UpgradeAsync(Items.Where(i => i.IsSelected).ToList()),
            () => !IsBusy && Items.Any(i => i.IsSelected));
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsBusy && _cts is { IsCancellationRequested: false });
        SelectAllCommand = new RelayCommand(() => SetAll(true), () => !IsBusy && Items.Count > 0);
        SelectNoneCommand = new RelayCommand(() => SetAll(false), () => !IsBusy && Items.Count > 0);
    }

    public string Title => L.T("Uppdateringar", "Updates");

    public ObservableCollection<PackageUpdateItem> Items { get; } = [];

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand UpdateSelectedCommand { get; }

    public RelayCommand CancelCommand { get; }

    public RelayCommand SelectAllCommand { get; }

    public RelayCommand SelectNoneCommand { get; }

    public bool WingetMissing => !Winget.IsAvailable;

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    /// <summary>Listan har lästs in minst en gång (används av översikten).</summary>
    public bool IsLoaded
    {
        get => _isLoaded;
        private set => SetProperty(ref _isLoaded, value);
    }

    public int AvailableCount => Items.Count(i => i.Status.Length == 0 || i.Failed);

    public string SummaryText
    {
        get => _summaryText;
        private set => SetProperty(ref _summaryText, value);
    }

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
        if (WingetMissing)
        {
            SummaryText = L.T("Windows Pakethanterare (winget) finns inte på datorn. Installera eller uppdatera Appinstalleraren i Microsoft Store.", "Windows Package Manager (winget) is not on this computer. Install or update App Installer in Microsoft Store.");
            IsLoaded = true;
            return;
        }

        IsBusy = true;
        _cts = new CancellationTokenSource();
        SummaryText = L.T("Letar efter nyare versioner… (kan ta upp till en minut)", "Checking for newer versions… (can take up to a minute)");
        try
        {
            var updates = await Winget.GetUpdatesAsync(_cts.Token);
            Items.Clear();
            foreach (var update in updates.OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                Items.Add(new PackageUpdateItem(update));
            }

            SummaryText = Items.Count switch
            {
                0 => L.T("Alla program som winget känner till är uppdaterade.", "All programs that winget knows about are up to date."),
                1 => L.T("1 program kan uppdateras.", "1 program can be updated."),
                _ => L.T($"{Items.Count} program kan uppdateras.", $"{Items.Count} programs can be updated."),
            };
            IsLoaded = true;
            OnPropertyChanged(nameof(AvailableCount));
        }
        catch (OperationCanceledException)
        {
            SummaryText = L.T("Avbrutet.", "Cancelled.");
        }
        catch (Exception ex)
        {
            Log.Warning($"Programuppdateringar kunde inte läsas: {ex.Message}");
            SummaryText = L.T($"Det gick inte att läsa uppdateringarna: {ex.Message}", $"Could not read the updates: {ex.Message}");
            IsLoaded = true;
        }
        finally
        {
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private async Task UpgradeAsync(List<PackageUpdateItem> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        string what = items.Count == 1 ? items[0].Name : L.T($"{items.Count} program", $"{items.Count} programs");
        if (!Dialog.Confirm(
                L.T($"Uppdatera {what}?", $"Update {what}?"),
                L.T("Programmen uppdateras ett i taget med tillverkarnas egna installationsprogram. Stäng programmen först. Vissa installationsprogram frågar om administratörsbehörighet.", "The programs are updated one at a time with the manufacturers' own installers. Close the programs first. Some installers ask for administrator rights."),
                L.T("Uppdatera", "Update")))
        {
            return;
        }

        IsBusy = true;
        _cts = new CancellationTokenSource();
        int ok = 0;
        int failed = 0;
        try
        {
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (_cts.IsCancellationRequested)
                {
                    break;
                }

                SummaryText = L.T($"Uppdaterar {item.Name} ({i + 1} av {items.Count})…", $"Updating {item.Name} ({i + 1} of {items.Count})…");
                item.Failed = false;
                item.Status = L.T("Uppdaterar…", "Updating…");
                try
                {
                    var result = await Winget.UpgradeAsync(item.Package, _cts.Token);
                    item.Failed = !result.Success;
                    item.Status = result.Message;
                    if (result.Success)
                    {
                        ok++;
                        item.IsSelected = false;
                    }
                    else
                    {
                        failed++;
                    }
                }
                catch (OperationCanceledException)
                {
                    item.Status = L.T("Avbrutet", "Cancelled");
                    break;
                }
                catch (Exception ex)
                {
                    item.Failed = true;
                    item.Status = L.T($"Misslyckades: {ex.Message}", $"Failed: {ex.Message}");
                    failed++;
                }
            }
        }
        finally
        {
            IsBusy = false;
            _cts?.Dispose();
            _cts = null;
            OnPropertyChanged(nameof(AvailableCount));
        }

        SummaryText = failed == 0
            ? L.T($"Klart! {ok} program uppdaterades.", $"Done! {ok} programs were updated.")
            : L.T($"{ok} program uppdaterades, {failed} misslyckades. Se kolumnen Status.", $"{ok} programs were updated, {failed} failed. See the Status column.");
    }

    private void SetAll(bool value)
    {
        foreach (var item in Items)
        {
            item.IsSelected = value;
        }
    }
}
