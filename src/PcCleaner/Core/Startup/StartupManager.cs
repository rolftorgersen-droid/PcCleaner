using System.Diagnostics;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace PcCleaner.Core.Startup;

/// <summary>
/// Läser och ändrar program som startar automatiskt.
///
/// Program stängs av på samma sätt som i Aktivitetshanteraren: posten ligger
/// kvar, men Windows får en markering under "StartupApproved" om att den inte
/// ska startas. Det går därför alltid att slå på programmet igen, och
/// ändringen syns även i Aktivitetshanteraren och i Windows inställningar.
/// </summary>
public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    // Första byten i Windows markering: jämnt tal betyder påslagen, udda avstängd.
    private const byte EnabledFlag = 0x02;
    private const byte DisabledFlag = 0x03;

    public static IReadOnlyList<StartupEntry> GetAll()
    {
        var entries = new List<StartupEntry>();

        ReadRegistry(RegistryHive.CurrentUser, RegistryView.Registry64, StartupSource.UserRegistry, entries);
        ReadRegistry(RegistryHive.LocalMachine, RegistryView.Registry64, StartupSource.MachineRegistry, entries);
        if (Environment.Is64BitOperatingSystem)
        {
            ReadRegistry(RegistryHive.LocalMachine, RegistryView.Registry32, StartupSource.MachineRegistry32, entries);
        }

        ReadFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupSource.UserFolder, entries);
        ReadFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), StartupSource.CommonFolder, entries);

        return entries
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Slår på eller stänger av en post. Kastar UnauthorizedAccessException utan behörighet.</summary>
    public static void SetEnabled(StartupEntry entry, bool enabled)
    {
        var (hive, subKey) = ApprovalLocation(entry.Source);

        // Markeringen är 12 byte: en flagga, tre tomma byte och tidpunkten då posten stängdes av.
        var data = new byte[12];
        data[0] = enabled ? EnabledFlag : DisabledFlag;
        if (!enabled)
        {
            BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()).CopyTo(data, 4);
        }

        using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        using var key = baseKey.CreateSubKey(ApprovedKey + subKey, writable: true);
        key.SetValue(entry.ApprovalName, data, RegistryValueKind.Binary);
    }

    private static void ReadRegistry(RegistryHive hive, RegistryView view, StartupSource source, List<StartupEntry> entries)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var run = baseKey.OpenSubKey(RunKey);
            if (run is null)
            {
                return;
            }

            foreach (string name in run.GetValueNames())
            {
                if (string.IsNullOrWhiteSpace(name) || run.GetValue(name) is not string command ||
                    string.IsNullOrWhiteSpace(command))
                {
                    continue;
                }

                string? file = ResolveFile(command);
                entries.Add(new StartupEntry(
                    name,
                    command,
                    source,
                    name,
                    IsEnabled(source, name),
                    GetPublisher(file),
                    file));
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Nyckeln går inte att läsa; hoppa över den.
        }
    }

    private static void ReadFolder(string folder, StartupSource source, List<StartupEntry> entries)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return;
        }

        try
        {
            foreach (string file in Directory.EnumerateFiles(folder))
            {
                string fileName = Path.GetFileName(file);
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                entries.Add(new StartupEntry(
                    Path.GetFileNameWithoutExtension(file),
                    file,
                    source,
                    fileName,
                    IsEnabled(source, fileName),
                    GetPublisher(file),
                    file));
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Mappen går inte att läsa; hoppa över den.
        }
    }

    private static bool IsEnabled(StartupSource source, string approvalName)
    {
        var (hive, subKey) = ApprovalLocation(source);
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(ApprovedKey + subKey);
            return key?.GetValue(approvalName) is not byte[] { Length: > 0 } data || (data[0] & 1) == 0;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            return true;
        }
    }

    private static (RegistryHive Hive, string SubKey) ApprovalLocation(StartupSource source) => source switch
    {
        StartupSource.UserRegistry => (RegistryHive.CurrentUser, "Run"),
        StartupSource.MachineRegistry => (RegistryHive.LocalMachine, "Run"),
        StartupSource.MachineRegistry32 => (RegistryHive.LocalMachine, "Run32"),
        StartupSource.UserFolder => (RegistryHive.CurrentUser, "StartupFolder"),
        StartupSource.CommonFolder => (RegistryHive.LocalMachine, "StartupFolder"),
        _ => throw new ArgumentOutOfRangeException(nameof(source)),
    };

    /// <summary>Hittar programfilen i ett kommando, om den finns på disken.</summary>
    private static string? ResolveFile(string command)
    {
        try
        {
            string file = Environment.ExpandEnvironmentVariables(CommandLine.Split(command).File);
            return Path.IsPathFullyQualified(file) && File.Exists(file) ? file : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static string? GetPublisher(string? file)
    {
        if (file is null || !file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            string? company = FileVersionInfo.GetVersionInfo(file).CompanyName?.Trim();
            return string.IsNullOrEmpty(company) ? null : company;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            return null;
        }
    }

    private static bool IsExpected(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or SecurityException;
}
