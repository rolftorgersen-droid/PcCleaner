using System.Diagnostics;
using System.Windows.Threading;
using PcCleaner.Core;
using PcCleaner.Core.Storage;
using PcCleaner.Core.Updates;
using PcCleaner.Dialogs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Raden överst i fönstret som visas när en ny version finns.</summary>
public sealed class UpdateViewModel : ObservableObject
{
    private readonly DispatcherTimer _timer;
    private UpdateInfo? _info;
    private bool _isVisible;
    private bool _isDownloading;
    private double _progress;
    private string _heading = "";
    private string _text = "";
    private bool _isChecking;
    private string _statusText = "";
    private CancellationTokenSource? _download;

    public UpdateViewModel()
    {
        InstallCommand = new AsyncRelayCommand(InstallAsync, () => _info is not null && !IsDownloading);
        NotesCommand = new RelayCommand(ShowNotes, () => _info is not null);
        LaterCommand = new RelayCommand(Later);
        SkipCommand = new RelayCommand(Skip, () => _info is not null && !IsDownloading);
        CheckNowCommand = new AsyncRelayCommand(() => CheckAsync(manual: true), () => !IsChecking);

        // Kontrollera kort efter start och sedan var tolfte timme.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += async (_, _) =>
        {
            _timer.Interval = TimeSpan.FromHours(12);
            if (AppSettings.Current.CheckForUpdates && !IsVisible)
            {
                await CheckAsync(manual: false);
            }
        };
        _timer.Start();
    }

    public AsyncRelayCommand InstallCommand { get; }

    public RelayCommand NotesCommand { get; }

    public RelayCommand LaterCommand { get; }

    public RelayCommand SkipCommand { get; }

    public AsyncRelayCommand CheckNowCommand { get; }

    public bool IsVisible
    {
        get => _isVisible;
        private set => SetProperty(ref _isVisible, value);
    }

    public bool IsDownloading
    {
        get => _isDownloading;
        private set => SetProperty(ref _isDownloading, value);
    }

    public double Progress
    {
        get => _progress;
        private set => SetProperty(ref _progress, value);
    }

    public string Heading
    {
        get => _heading;
        private set => SetProperty(ref _heading, value);
    }

    public string Text
    {
        get => _text;
        private set => SetProperty(ref _text, value);
    }

    public bool IsChecking
    {
        get => _isChecking;
        private set => SetProperty(ref _isChecking, value);
    }

    /// <summary>Resultatet av senaste kontrollen, visas under Inställningar.</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public async Task CheckAsync(bool manual)
    {
        if (IsChecking)
        {
            return;
        }

        IsChecking = true;
        StatusText = L.T("Söker efter uppdateringar…", "Checking for updates…");
        try
        {
            var info = await Updater.CheckAsync();
            if (info is null)
            {
                StatusText = L.T($"Du har den senaste versionen ({AppInfo.Version}). Kontrollerat {DateTime.Now:HH:mm}.", $"You have the latest version ({AppInfo.Version}). Checked {DateTime.Now:HH:mm}.");
                return;
            }

            StatusText = L.T($"Version {info.Version} finns att installera.", $"Version {info.Version} is available to install.");
            if (!manual && info.Version == AppSettings.Current.SkippedVersion)
            {
                return;
            }

            _info = info;
            Heading = L.T($"PcCleaner {info.Version} finns", $"PcCleaner {info.Version} is available");
            Text = FirstLine(info.Notes) ?? L.T("En ny version med förbättringar kan installeras.", "A new version with improvements can be installed.");
            IsVisible = true;
            Log.Info($"Ny version hittad: {info.Version}");
        }
        catch (Exception ex)
        {
            StatusText = L.T("Det gick inte att söka efter uppdateringar. Kontrollera internetanslutningen.", "Could not check for updates. Check your internet connection.");
            if (manual)
            {
                Dialog.Show(L.T("Ingen kontakt", "No connection"), L.T($"Det gick inte att söka efter uppdateringar just nu.\n\n{ex.Message}", $"Could not check for updates right now.\n\n{ex.Message}"), DialogKind.Warning);
            }
        }
        finally
        {
            IsChecking = false;
        }
    }

    private async Task InstallAsync()
    {
        if (_info is not { } info)
        {
            return;
        }

        IsDownloading = true;
        _download = new CancellationTokenSource();
        try
        {
            var progress = new Progress<(double Fraction, string Text)>(p =>
            {
                Progress = p.Fraction;
                Text = p.Text;
            });

            string file = await Updater.DownloadAsync(info, progress, _download.Token);
            Text = L.T("Installerar … PcCleaner startar om när det är klart.", "Installing … PcCleaner restarts when it is done.");
            Updater.InstallAndExit(file);
        }
        catch (OperationCanceledException)
        {
            Text = L.T("Nedladdningen avbröts.", "The download was cancelled.");
        }
        catch (Exception ex)
        {
            Log.Error("Uppdateringen misslyckades", ex);
            Text = L.T("Uppdateringen misslyckades.", "The update failed.");
            Dialog.Show(
                L.T("Uppdateringen misslyckades", "The update failed"),
                L.T($"{ex.Message}\n\nDu kan också ladda ner den nya versionen från {AppInfo.DownloadPage}", $"{ex.Message}\n\nYou can also download the new version from {AppInfo.DownloadPage}"),
                DialogKind.Error);
        }
        finally
        {
            IsDownloading = false;
            Progress = 0;
        }
    }

    private void ShowNotes()
    {
        if (_info is not { } info)
        {
            return;
        }

        string notes = string.IsNullOrWhiteSpace(info.Notes) ? L.T("Förbättringar och rättningar.", "Improvements and fixes.") : info.Notes.Trim();
        if (Dialog.Confirm(L.T($"Nyheter i version {info.Version}", $"What's new in version {info.Version}"), notes, L.T("Öppna webbsidan", "Open web page"), DialogKind.Info, L.T("Stäng", "Close")))
        {
            OpenUrl(string.IsNullOrEmpty(info.PageUrl) ? AppInfo.DownloadPage : info.PageUrl);
        }
    }

    private void Later()
    {
        _download?.Cancel();
        IsVisible = false;
    }

    private void Skip()
    {
        if (_info is not null)
        {
            AppSettings.Current.SkippedVersion = _info.Version;
            AppSettings.Current.Save();
        }

        IsVisible = false;
    }

    private static string? FirstLine(string notes)
    {
        string? line = notes.Split('\n')
            .Select(l => l.Trim().TrimStart('-', '*', ' ').Trim())
            .FirstOrDefault(l => l.Length > 0 && !l.StartsWith('#'));
        return line?.Replace("**", "");
    }

    public static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning($"Kunde inte öppna {url}: {ex.Message}");
        }
    }
}
