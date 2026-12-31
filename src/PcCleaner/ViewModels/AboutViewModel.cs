using PcCleaner.Core;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>Sidan Om PcCleaner.</summary>
public sealed class AboutViewModel : ObservableObject
{
    public AboutViewModel()
    {
        OpenWebsiteCommand = new RelayCommand(() => UpdateViewModel.OpenUrl(AppInfo.DownloadPage));
        OpenGitHubCommand = new RelayCommand(() => UpdateViewModel.OpenUrl(AppInfo.RepoUrl));
    }

    public string Title => L.T("Om PcCleaner", "About PcCleaner");

    public string VersionText => $"Version {AppInfo.Version}";

    public string BuildText => L.T($"Byggd {AppInfo.BuildDate:yyyy-MM-dd}", $"Built {AppInfo.BuildDate:yyyy-MM-dd}");

    public string Description => AppInfo.Description;

    public string Copyright => AppInfo.Copyright;

    public string RuntimeText => L.T($"{AppInfo.Runtime} · {(AdminHelper.IsRunningAsAdmin ? "körs som administratör" : "körs som vanlig användare")}", $"{AppInfo.Runtime} · {(AdminHelper.IsRunningAsAdmin ? "running as administrator" : "running as standard user")}");

    public string WebsiteText => "rolfit.se/program/pccleaner";

    public string GitHubText => "github.com/rolftorgersen-droid/PcCleaner";

    public RelayCommand OpenWebsiteCommand { get; }

    public RelayCommand OpenGitHubCommand { get; }
}
