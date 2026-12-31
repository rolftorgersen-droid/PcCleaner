using System.IO;
using System.Reflection;

namespace PcCleaner.Core;

/// <summary>Versions- och produktinformation (sätts i Directory.Build.props).</summary>
public static class AppInfo
{
    private static readonly Assembly Asm = typeof(AppInfo).Assembly;

    public const string Name = "PcCleaner";

    public const string RepoUrl = "https://github.com/rolftorgersen-droid/PcCleaner";

    /// <summary>Nedladdningssidan på rolfit.se.</summary>
    public static string DownloadPage => L.T("https://rolfit.se/program/pccleaner/", "https://rolfit.se/program/pccleaner/en.html");

    /// <summary>%LocalAppData%\PcCleaner – inställningar, historik och logg.</summary>
    public static string DataFolder
    {
        get
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>T.ex. "1.0.0".</summary>
    public static string Version { get; } = ReadVersion();

    public static string Copyright =>
        Asm.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? "";

    public static string Description =>
        L.T(
            Asm.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? "",
            "Cleans your computer: removes junk files and cache, uninstalls programs and their leftovers, and controls what starts automatically.");

    public static DateTime BuildDate { get; } = ReadBuildDate();

    public static string Runtime => System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;

    private static string ReadVersion()
    {
        string? info = Asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            int plus = info.IndexOf('+');
            return plus >= 0 ? info[..plus] : info;
        }

        var v = Asm.GetName().Version;
        return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    private static DateTime ReadBuildDate()
    {
        try
        {
            string? path = Environment.ProcessPath;
            return string.IsNullOrEmpty(path) ? DateTime.Now : File.GetLastWriteTime(path);
        }
        catch (Exception)
        {
            return DateTime.Now;
        }
    }
}
