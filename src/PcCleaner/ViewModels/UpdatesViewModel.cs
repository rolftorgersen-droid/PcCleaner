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

    public string Title => "Uppdateringar";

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

    public int AvailableCount => Items.Count(i => i.Status.Length == 0 || i.Status.StartsWith("Misslyckades", StringComparison.Ordinal));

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
            SummaryText = "Windows Pakethanterare (winget) finns inte på datorn. Installera eller uppdatera Appinstalleraren i Microsoft Store.";
            IsLoaded = true;
            return;
        }

        IsBusy = true;
        _cts = new CancellationTokenSource();
        SummaryText = "Letar efter nyare versioner… (kan ta upp till en minut)";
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
                0 => "Alla program som winget känner till är uppdaterade.",
                1 => "1 program kan uppdateras.",
                _ => $"{Items.Count} program kan uppdateras.",
            };
            IsLoaded = true;
            OnPropertyChanged(nameof(AvailableCount));
        }
        catch (OperationCanceledException)
        {
            SummaryText = "Avbrutet.";
        }
        catch (Exception ex)
        {
            Log.Warning($"Programuppdateringar kunde inte läsas: {ex.Message}");
            SummaryText = $"Det gick inte att läsa uppdateringarna: {ex.Message}";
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

        string what = items.Count == 1 ? items[0].Name : $"{items.Count} program";
        if (!Dialog.Confirm(
                $"Uppdatera {what}?",
                "Programmen uppdateras ett i taget med tillverkarnas egna installationsprogram. Stäng programmen först. Vissa installationsprogram frågar om administratörsbehörighet.",
                "Uppdatera"))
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

                SummaryText = $"Uppdaterar {item.Name} ({i + 1} av {items.Count})…";
                item.Status = "Uppdaterar…";
                try
                {
                    var result = await Winget.UpgradeAsync(item.Package, _cts.Token);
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
                    item.Status = "Avbrutet";
                    break;
                }
                catch (Exception ex)
                {
                    item.Status = $"Misslyckades: {ex.Message}";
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
            ? $"Klart! {ok} program uppdaterades."
            : $"{ok} program uppdaterades, {failed} misslyckades. Se kolumnen Status.";
    }

    private void SetAll(bool value)
    {
        foreach (var item in Items)
        {
            item.IsSelected = value;
        }
    }
}
