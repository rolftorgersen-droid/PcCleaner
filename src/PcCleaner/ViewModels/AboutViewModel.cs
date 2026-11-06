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

    public string Title => "Om PcCleaner";

    public string VersionText => $"Version {AppInfo.Version}";

    public string BuildText => $"Byggd {AppInfo.BuildDate:yyyy-MM-dd}";

    public string Description => AppInfo.Description;

    public string Copyright => AppInfo.Copyright;

    public string RuntimeText => $"{AppInfo.Runtime} · {(AdminHelper.IsRunningAsAdmin ? "körs som administratör" : "körs som vanlig användare")}";

    public string WebsiteText => "rolfit.se/program/pccleaner";

    public string GitHubText => "github.com/rolftorgersen-droid/PcCleaner";

    public RelayCommand OpenWebsiteCommand { get; }

    public RelayCommand OpenGitHubCommand { get; }
}
