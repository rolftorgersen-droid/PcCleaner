using System.Diagnostics;
using System.IO;
using System.Security;
using Microsoft.Win32;
using PcCleaner.Core.Programs;

namespace PcCleaner.Core.Startup;

/// <summary>
/// Läser och ändrar program som startar automatiskt.
///
/// Program i registret och autostartmapparna stängs av på samma sätt som i
/// Aktivitetshanteraren: posten ligger kvar, men Windows får en markering under
/// "StartupApproved" om att den inte ska startas. Det går därför alltid att slå på
/// programmet igen, och ändringen syns även i Aktivitetshanteraren och i Windows
/// inställningar. Schemalagda uppgifter stängs av i Schemaläggaren, och Store-appar
/// på samma sätt som i Windows inställningar för autostart.
/// </summary>
public static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    private const string StoreStateKey = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\";

    // Första byten i Windows markering: jämnt tal betyder påslagen, udda avstängd.
    private const byte EnabledFlag = 0x02;
    private const byte DisabledFlag = 0x03;

    // Värden för Store-appars autostart.
    private const int StoreDisabled = 0;
    private const int StoreDisabledByUser = 1;
    private const int StoreEnabled = 2;
    private const int StoreDisabledByPolicy = 3;
    private const int StoreEnabledByPolicy = 4;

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
        ReadScheduledTasks(entries);
        ReadStoreApps(entries);

        return entries
            .OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Slår på eller stänger av en post. Kastar UnauthorizedAccessException utan behörighet.</summary>
    public static void SetEnabled(StartupEntry entry, bool enabled)
    {
        switch (entry.Source)
        {
            case StartupSource.ScheduledTask:
                ScheduledTasks.SetEnabled(entry.ApprovalName, enabled);
                break;

            case StartupSource.StoreApp:
                using (var key = Registry.CurrentUser.CreateSubKey(StoreStateKey + entry.ApprovalName.Replace('|', '\\'), writable: true))
                {
                    key.SetValue("State", enabled ? StoreEnabled : StoreDisabledByUser, RegistryValueKind.DWord);
                }

                break;

            default:
                SetApproved(entry, enabled);
                break;
        }

        Log.Info($"Autostart {(enabled ? "på" : "av")}: {entry.Name} ({entry.LocationText})");
    }

    /// <summary>
    /// Tar bort en post vars program inte finns kvar. Genvägar flyttas till papperskorgen.
    /// Kastar UnauthorizedAccessException utan behörighet.
    /// </summary>
    public static void Remove(StartupEntry entry)
    {
        switch (entry.Source)
        {
            case StartupSource.UserRegistry:
            case StartupSource.MachineRegistry:
            case StartupSource.MachineRegistry32:
            {
                var (hive, view) = RegistryLocation(entry.Source);
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var run = baseKey.OpenSubKey(RunKey, writable: true)
                                ?? throw new InvalidOperationException(L.T("Autostartnyckeln finns inte.", "The startup registry key does not exist."));
                run.DeleteValue(entry.ApprovalName, throwOnMissingValue: false);
                RemoveApproval(entry);
                break;
            }

            case StartupSource.UserFolder:
            case StartupSource.CommonFolder:
                if (!ShellFiles.MoveToRecycleBin(entry.Command))
                {
                    throw new UnauthorizedAccessException(L.T("Genvägen kunde inte tas bort.", "The shortcut could not be deleted."));
                }

                RemoveApproval(entry);
                break;

            case StartupSource.ScheduledTask:
                ScheduledTasks.Delete(entry.ApprovalName);
                break;

            default:
                throw new InvalidOperationException(L.T("Den här posten kan inte tas bort här.", "This entry cannot be removed here."));
        }

        Log.Info($"Tog bort autostartpost: {entry.Name} ({entry.LocationText})");
    }

    private static void SetApproved(StartupEntry entry, bool enabled)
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

    private static void RemoveApproval(StartupEntry entry)
    {
        try
        {
            var (hive, subKey) = ApprovalLocation(entry.Source);
            using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey(ApprovedKey + subKey, writable: true);
            key?.DeleteValue(entry.ApprovalName, throwOnMissingValue: false);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Markeringen är inte viktig när posten ändå är borta.
        }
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

                string parsed = ExpandedFile(command);
                string? file = Path.IsPathFullyQualified(parsed) && File.Exists(parsed) ? parsed : null;
                entries.Add(new StartupEntry(
                    name,
                    command,
                    source,
                    name,
                    IsEnabled(source, name),
                    GetPublisher(file),
                    file,
                    IsBroken: ScheduledTasks.IsMissing(parsed)));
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

                // För genvägar visas programmet som genvägen pekar på.
                string? target = file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ShortcutTarget(file) : null;
                bool broken = target is not null && ScheduledTasks.IsMissing(target);
                string? program = target is not null && File.Exists(target) ? target : null;

                entries.Add(new StartupEntry(
                    Path.GetFileNameWithoutExtension(file),
                    file,
                    source,
                    fileName,
                    IsEnabled(source, fileName),
                    GetPublisher(program ?? file),
                    file,
                    IsBroken: broken));
            }
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // Mappen går inte att läsa; hoppa över den.
        }
    }

    private static void ReadScheduledTasks(List<StartupEntry> entries)
    {
        foreach (var task in ScheduledTasks.GetLogonTasks())
        {
            string? file = task.ProgramFile is not null && File.Exists(task.ProgramFile) ? task.ProgramFile : null;
            entries.Add(new StartupEntry(
                task.Name,
                task.Command,
                StartupSource.ScheduledTask,
                task.Path,
                task.Enabled,
                GetPublisher(file),
                file,
                IsBroken: ScheduledTasks.IsMissing(task.ProgramFile)));
        }
    }

    private static void ReadStoreApps(List<StartupEntry> entries)
    {
        foreach (var task in StoreApps.GetStartupTasks())
        {
            int? state = null;
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey($@"{StoreStateKey}{task.FamilyName}\{task.TaskId}");
                state = key?.GetValue("State") as int?;
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                // Okänt läge; visa manifestets standardvärde.
            }

            bool enabled = state is null
                ? task.EnabledByDefault
                : state is StoreEnabled or StoreEnabledByPolicy;
            bool locked = state is StoreDisabledByPolicy or StoreEnabledByPolicy;

            entries.Add(new StartupEntry(
                task.AppName,
                $"{task.FamilyName} · {task.TaskId}",
                StartupSource.StoreApp,
                $"{task.FamilyName}|{task.TaskId}",
                enabled,
                string.IsNullOrWhiteSpace(task.Publisher) ? null : task.Publisher,
                null,
                IsLocked: locked));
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

    private static (RegistryHive Hive, RegistryView View) RegistryLocation(StartupSource source) => source switch
    {
        StartupSource.UserRegistry => (RegistryHive.CurrentUser, RegistryView.Registry64),
        StartupSource.MachineRegistry => (RegistryHive.LocalMachine, RegistryView.Registry64),
        StartupSource.MachineRegistry32 => (RegistryHive.LocalMachine, RegistryView.Registry32),
        _ => throw new ArgumentOutOfRangeException(nameof(source)),
    };

    /// <summary>Programfilen i ett kommando, med miljövariabler utbytta.</summary>
    private static string ExpandedFile(string command)
    {
        try
        {
            return Environment.ExpandEnvironmentVariables(CommandLine.Split(command).File);
        }
        catch (ArgumentException)
        {
            return "";
        }
    }

    /// <summary>Vart en genväg (.lnk) pekar, via Windows Script Host.</summary>
    private static string? ShortcutTarget(string shortcut)
    {
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null)
            {
                return null;
            }

            dynamic shell = Activator.CreateInstance(type)!;
            dynamic link = shell.CreateShortcut(shortcut);
            string target = link.TargetPath;
            return string.IsNullOrWhiteSpace(target) ? null : Environment.ExpandEnvironmentVariables(target);
        }
        catch (Exception ex)
        {
            Log.Warning($"Genvägen {shortcut} kunde inte läsas: {ex.Message}");
            return null;
        }
    }

    private static string? GetPublisher(string? file)
    {
        if (file is null || !file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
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
