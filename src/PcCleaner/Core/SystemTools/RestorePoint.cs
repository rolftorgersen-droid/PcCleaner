using System.Management;

namespace PcCleaner.Core.SystemTools;

/// <summary>Resultatet av ett försök att skapa en återställningspunkt.</summary>
public sealed record RestorePointResult(bool Created, string Message);

/// <summary>
/// Skapar en återställningspunkt i Windows (Systemskydd) innan PcCleaner gör ändringar
/// i systemet, så att det går att backa om något går fel. Kräver administratör.
/// </summary>
public static class RestorePoint
{
    private const uint ModifySettings = 12;
    private const uint BeginSystemChange = 100;

    public static RestorePointResult TryCreate(string description)
    {
        if (!AdminHelper.IsRunningAsAdmin)
        {
            return new RestorePointResult(false, L.T("Ingen återställningspunkt skapades – det kräver att PcCleaner körs som administratör.", "No restore point was created – PcCleaner must be run as administrator for that."));
        }

        try
        {
            DateTime before = DateTime.Now.AddMinutes(-1);
            var scope = new ManagementScope(@"\\.\root\default");
            using var restore = new ManagementClass(scope, new ManagementPath("SystemRestore"), null);
            using var input = restore.GetMethodParameters("CreateRestorePoint");
            input["Description"] = description;
            input["RestorePointType"] = ModifySettings;
            input["EventType"] = BeginSystemChange;

            using var output = restore.InvokeMethod("CreateRestorePoint", input, null);
            uint code = Convert.ToUInt32(output?["ReturnValue"] ?? 1u);
            if (code != 0)
            {
                Log.Warning($"Återställningspunkt kunde inte skapas, kod {code}.");
                return new RestorePointResult(false, L.T("Ingen återställningspunkt skapades. Systemskydd är troligen avstängt för enheten (Kontrollpanelen → System → Systemskydd).", "No restore point was created. System Protection is probably turned off for the drive (Control Panel → System → System Protection)."));
            }

            // Windows skapar högst en punkt per dygn och svarar ändå "klart"; kontrollera att den finns.
            if (LatestCreated() is { } latest && latest >= before)
            {
                Log.Info($"Återställningspunkt skapad: {description}");
                return new RestorePointResult(true, L.T($"Återställningspunkt skapad {latest:HH:mm}.", $"Restore point created {latest:HH:mm}."));
            }

            return new RestorePointResult(false, L.T("Windows skapade ingen ny återställningspunkt eftersom en redan skapats det senaste dygnet. Den går att använda om något behöver backas.", "Windows did not create a new restore point because one was already created in the last 24 hours. It can be used if something needs to be undone."));
        }
        catch (Exception ex)
        {
            Log.Warning($"Återställningspunkt kunde inte skapas: {ex.Message}");
            return new RestorePointResult(false, L.T($"Ingen återställningspunkt skapades ({ex.Message}).", $"No restore point was created ({ex.Message})."));
        }
    }

    private static DateTime? LatestCreated()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\default", "SELECT CreationTime FROM SystemRestore");
            DateTime? latest = null;
            foreach (ManagementBaseObject point in searcher.Get())
            {
                using (point)
                {
                    if (point["CreationTime"] is string text)
                    {
                        var time = ManagementDateTimeConverter.ToDateTime(text);
                        if (latest is null || time > latest)
                        {
                            latest = time;
                        }
                    }
                }
            }

            return latest;
        }
        catch (Exception ex)
        {
            Log.Warning($"Återställningspunkterna kunde inte läsas: {ex.Message}");
            return null;
        }
    }
}
