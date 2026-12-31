using System.Management;
using System.Text.RegularExpressions;
using PcCleaner.Core.SystemTools;

namespace PcCleaner.Core.Cleaning;

/// <summary>
/// Gamla återställningspunkter på systemenheten. Den senaste behålls alltid,
/// så att det fortfarande går att backa till den.
/// </summary>
public sealed partial class ShadowCopyTarget : CleanTarget
{
    public ShadowCopyTarget()
        : base(
            ("Gamla återställningspunkter", "Old restore points"),
            L.T("Äldre återställningspunkter på systemenheten. Den senaste behålls alltid. Storleken är uppskattad.", "Older restore points on the system drive. The latest one is always kept. The size is an estimate."),
            requiresAdmin: true,
            selectedByDefault: false)
    {
    }

    public override IReadOnlyList<string> Locations => [L.T($"Återställningspunkter på {SystemDrive.Letter}", $"Restore points on {SystemDrive.Letter}")];

    public override ScanResult Scan(CancellationToken ct)
    {
        var points = RestorePoints();
        if (points.Count <= 1)
        {
            return new ScanResult(0, 0);
        }

        long used = UsedSpace();
        long estimate = used > 0 ? used * (points.Count - 1) / points.Count : 0;
        return new ScanResult(estimate, points.Count - 1, SizeUnknown: used <= 0);
    }

    public override CleanResult Clean(IProgress<int>? progress, CancellationToken ct)
    {
        var points = RestorePoints();
        long before = SystemDrive.FreeSpace();
        int deleted = 0;
        int failed = 0;

        // Alla utom den senaste, äldst först.
        foreach (var point in points.Take(points.Count - 1))
        {
            if (ct.IsCancellationRequested)
            {
                break;
            }

            try
            {
                using var shadow = new ManagementObject(@"root\cimv2", $"Win32_ShadowCopy.ID='{point.Id}'", null);
                shadow.Delete();
                deleted++;
                progress?.Report(deleted);
            }
            catch (Exception ex)
            {
                Log.Warning($"Återställningspunkt {point.Id} kunde inte tas bort: {ex.Message}");
                failed++;
            }
        }

        Log.Info($"Tog bort {deleted} gamla återställningspunkter.");
        return new CleanResult(Math.Max(0, SystemDrive.FreeSpace() - before), deleted, failed);
    }

    private sealed record Point(string Id, string InstallDate);

    /// <summary>Återställningspunkterna på systemenheten, äldst först.</summary>
    private static List<Point> RestorePoints()
    {
        var list = new List<Point>();
        string? volume = SystemVolumeGuid();
        if (volume is null)
        {
            return list;
        }

        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\cimv2", "SELECT ID, InstallDate, VolumeName, ClientAccessible FROM Win32_ShadowCopy");
            foreach (ManagementBaseObject shadow in searcher.Get())
            {
                using (shadow)
                {
                    // Bara Windows egna återställningspunkter, inte andra programs skuggkopior.
                    if (shadow["ClientAccessible"] is not true ||
                        shadow["VolumeName"] is not string name ||
                        !string.Equals(VolumeId(name), volume, StringComparison.OrdinalIgnoreCase) ||
                        shadow["ID"] is not string id)
                    {
                        continue;
                    }

                    list.Add(new Point(id, shadow["InstallDate"] as string ?? ""));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"Återställningspunkterna kunde inte läsas: {ex.Message}");
        }

        // WMI-datum ("20261120081500.000000+060") sorteras rätt som text.
        return list.OrderBy(p => p.InstallDate, StringComparer.Ordinal).ToList();
    }

    private static long UsedSpace()
    {
        string? volume = SystemVolumeGuid();
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\cimv2", "SELECT UsedSpace, Volume FROM Win32_ShadowStorage");
            foreach (ManagementBaseObject storage in searcher.Get())
            {
                using (storage)
                {
                    if (storage["Volume"] is string reference && string.Equals(VolumeId(reference), volume, StringComparison.OrdinalIgnoreCase))
                    {
                        return Convert.ToInt64(storage["UsedSpace"] ?? 0L);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"Utrymmet för återställningspunkter kunde inte läsas: {ex.Message}");
        }

        return 0;
    }

    private static string? SystemVolumeGuid()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\cimv2", $"SELECT DeviceID FROM Win32_Volume WHERE DriveLetter = '{SystemDrive.Letter}'");
            foreach (ManagementBaseObject volume in searcher.Get())
            {
                using (volume)
                {
                    if (volume["DeviceID"] is string id)
                    {
                        return VolumeId(id);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"Systemenheten kunde inte läsas: {ex.Message}");
        }

        return null;
    }

    private static string? VolumeId(string text)
    {
        var match = VolumeGuid().Match(text);
        return match.Success ? match.Value : null;
    }

    [GeneratedRegex(@"\{[0-9A-Fa-f\-]{36}\}")]
    private static partial Regex VolumeGuid();
}
