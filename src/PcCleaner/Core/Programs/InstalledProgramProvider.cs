using System.Globalization;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace PcCleaner.Core.Programs;

/// <summary>
/// Läser installerade program från samma registernycklar som Windows
/// "Installerade appar" använder. Systemkomponenter och uppdateringar
/// filtreras bort.
/// </summary>
public static class InstalledProgramProvider
{
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public static IReadOnlyList<InstalledProgram> GetAll()
    {
        var programs = new Dictionary<string, InstalledProgram>(StringComparer.OrdinalIgnoreCase);

        // 64-bitars program, 32-bitarsprogram och program som bara installerats för den här användaren.
        // Därefter Microsoft Store-apparna.
        ReadHive(RegistryHive.LocalMachine, RegistryView.Registry64, programs);
        ReadHive(RegistryHive.LocalMachine, RegistryView.Registry32, programs);
        ReadHive(RegistryHive.CurrentUser, RegistryView.Registry64, programs);
        ReadHive(RegistryHive.CurrentUser, RegistryView.Registry32, programs);

        var all = programs.Values.ToList();
        all.AddRange(StoreApps.GetAll());

        return all
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static void ReadHive(RegistryHive hive, RegistryView view, Dictionary<string, InstalledProgram> programs)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var uninstall = baseKey.OpenSubKey(UninstallKey);
            if (uninstall is null)
            {
                return;
            }

            foreach (string subKeyName in uninstall.GetSubKeyNames())
            {
                try
                {
                    using var entry = uninstall.OpenSubKey(subKeyName);
                    if (entry is not null && TryRead(entry, hive == RegistryHive.CurrentUser) is { } program)
                    {
                        // Samma program kan finnas i flera vyer; behåll den första.
                        programs.TryAdd($"{program.Name}|{program.Version}", program);
                    }
                }
                catch (Exception ex) when (IsExpected(ex))
                {
                    // En enskild post som inte går att läsa hoppas över.
                }
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Hela grenen saknas eller är spärrad.
        }
    }

    private static InstalledProgram? TryRead(RegistryKey entry, bool isPerUser)
    {
        string? name = GetString(entry, "DisplayName");
        if (name is null)
        {
            return null;
        }

        // Dolda systemkomponenter och uppdateringar (t.ex. KB-paket) visas inte heller i Windows lista.
        if (entry.GetValue("SystemComponent") is int systemComponent && systemComponent == 1)
        {
            return null;
        }

        if (GetString(entry, "ParentKeyName") is not null)
        {
            return null;
        }

        string? releaseType = GetString(entry, "ReleaseType");
        if (releaseType is not null &&
            (releaseType.Contains("Update", StringComparison.OrdinalIgnoreCase) ||
             releaseType.Contains("Hotfix", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        long? size = entry.GetValue("EstimatedSize") is int kilobytes && kilobytes > 0
            ? kilobytes * 1024L
            : null;

        return new InstalledProgram(
            name,
            GetString(entry, "Publisher"),
            GetString(entry, "DisplayVersion"),
            ParseInstallDate(GetString(entry, "InstallDate")),
            size,
            GetString(entry, "UninstallString"),
            GetString(entry, "InstallLocation"),
            isPerUser);
    }

    private static string? GetString(RegistryKey key, string name)
    {
        string? value = key.GetValue(name) as string;
        value = value?.Trim().Trim('\0');
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// <summary>Installationsdatum lagras som text i formatet ÅÅÅÅMMDD.</summary>
    private static DateTime? ParseInstallDate(string? value) =>
        DateTime.TryParseExact(value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    private static bool IsExpected(Exception ex) =>
        ex is SecurityException or UnauthorizedAccessException or IOException;
}
