using System.IO;
using System.Xml.Linq;
using Windows.ApplicationModel;
using Windows.Management.Deployment;

namespace PcCleaner.Core.Programs;

/// <summary>En autostartuppgift som en Store-app har deklarerat i sitt manifest.</summary>
public sealed record StoreStartupTask(string AppName, string Publisher, string FamilyName, string TaskId, bool EnabledByDefault);

/// <summary>
/// Microsoft Store-appar (paketerade appar) för den inloggade användaren.
/// Systemappar och ramverkspaket visas inte, på samma sätt som i Windows inställningar.
/// </summary>
public static class StoreApps
{
    public static IReadOnlyList<InstalledProgram> GetAll()
    {
        var list = new List<InstalledProgram>();
        foreach (var package in UserPackages())
        {
            try
            {
                string name = package.DisplayName;
                if (string.IsNullOrWhiteSpace(name) || name.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var v = package.Id.Version;
                list.Add(new InstalledProgram(
                    name,
                    NullIfEmpty(package.PublisherDisplayName),
                    $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}",
                    package.InstalledDate.LocalDateTime,
                    null,
                    null,
                    InstalledPath(package),
                    IsPerUser: true,
                    ProgramKind.Store,
                    package.Id.FullName));
            }
            catch (Exception ex)
            {
                Log.Warning($"Store-app kunde inte läsas: {ex.Message}");
            }
        }

        return list;
    }

    /// <summary>Avinstallerar en Store-app för den inloggade användaren.</summary>
    public static async Task UninstallAsync(string packageFullName)
    {
        var manager = new PackageManager();
        var result = await manager.RemovePackageAsync(packageFullName);
        if (result.ExtendedErrorCode is { } error)
        {
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.ErrorText) ? error.Message : result.ErrorText);
        }
    }

    /// <summary>Autostartuppgifter som Store-apparna har deklarerat i sina manifest.</summary>
    public static IReadOnlyList<StoreStartupTask> GetStartupTasks()
    {
        var tasks = new List<StoreStartupTask>();
        foreach (var package in UserPackages())
        {
            try
            {
                string? folder = InstalledPath(package);
                string manifest = folder is null ? "" : Path.Combine(folder, "AppxManifest.xml");
                if (!File.Exists(manifest))
                {
                    continue;
                }

                var doc = XDocument.Load(manifest);
                foreach (var element in doc.Descendants().Where(e => e.Name.LocalName == "StartupTask"))
                {
                    string? taskId = element.Attribute("TaskId")?.Value;
                    if (string.IsNullOrWhiteSpace(taskId))
                    {
                        continue;
                    }

                    bool enabled = string.Equals(element.Attribute("Enabled")?.Value, "true", StringComparison.OrdinalIgnoreCase);
                    string name = package.DisplayName;
                    if (string.IsNullOrWhiteSpace(name) || name.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
                    {
                        name = package.Id.Name;
                    }

                    tasks.Add(new StoreStartupTask(name, package.PublisherDisplayName, package.Id.FamilyName, taskId, enabled));
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"Manifest för {package.Id.Name} kunde inte läsas: {ex.Message}");
            }
        }

        return tasks;
    }

    private static IEnumerable<Package> UserPackages()
    {
        IEnumerable<Package> packages;
        try
        {
            // Tom sträng betyder den inloggade användaren; kräver inte administratör.
            packages = new PackageManager().FindPackagesForUser(string.Empty).ToList();
        }
        catch (Exception ex)
        {
            Log.Warning($"Store-apparna kunde inte läsas: {ex.Message}");
            yield break;
        }

        foreach (var package in packages)
        {
            bool include;
            try
            {
                include = !package.IsFramework &&
                          !package.IsResourcePackage &&
                          package.SignatureKind != PackageSignatureKind.System;
            }
            catch (Exception)
            {
                include = false;
            }

            if (include)
            {
                yield return package;
            }
        }
    }

    private static string? InstalledPath(Package package)
    {
        try
        {
            return package.InstalledLocation?.Path;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
