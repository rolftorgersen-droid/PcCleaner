using System.Diagnostics;
using System.IO;
using System.Security;
using PcCleaner.Core.Storage;

namespace PcCleaner.Core.Cleaning;

/// <summary>
/// Automatisk rensning en gång i veckan.
///
/// En uppgift i Windows Schemaläggaren ("PcCleaner veckorensning") startar PcCleaner med
/// <c>--autorensa</c> varje söndag kl. 12 – eller nästa gång datorn är på om den var avstängd då.
/// PcCleaner rensar då tyst exakt samma säkra kategorier som Snabbrensa (tillfälliga filer och cache,
/// inget som kräver administratör, aldrig papperskorgen eller Hämtade filer) och hoppar över program
/// som är igång. Inget fönster visas; resultatet hamnar i historiken och loggen.
/// Uppgiften körs som den inloggade användaren, utan administratörsrättigheter.
/// </summary>
public static class AutoClean
{
    public const string Argument = "--autorensa";
    public const string TaskName = "PcCleaner veckorensning";

    /// <summary>Samma urval som Snabbrensa på Översikt: säkert, utan administratör och utan papperskorg.</summary>
    public static bool IsQuickSafe(CleanTarget t) =>
        t.IsAvailable && !t.RequiresAdmin && t.SelectedByDefault && !t.UsesRecycleBin && t is not (RecycleBinTarget or CookieTarget);

    /// <summary>Körs när PcCleaner startas av Schemaläggaren. Visar inget fönster.</summary>
    public static void RunQuiet()
    {
        Log.Info("Automatisk veckorensning startar.");
        long freed = 0;
        int deleted = 0;
        var skipped = new List<string>();
        foreach (var target in CleanTargets.CreateDefault().Where(IsQuickSafe))
        {
            try
            {
                if (target.RunningProcesses().Count > 0)
                {
                    skipped.Add(target.Name);
                    continue;
                }

                var result = target.Clean(null, CancellationToken.None);
                freed += result.BytesFreed;
                deleted += result.FilesDeleted;
            }
            catch (Exception ex)
            {
                Log.Warning($"Veckorensning: {target.Name} kunde inte rensas: {ex.Message}");
            }
        }

        if (freed > 0 || deleted > 0)
        {
            CleanHistory.Add(new CleanRecord(DateTime.Now, freed, deleted, Automatic: true));
        }

        AppSettings.Current.LastAutoClean = DateTime.Now;
        AppSettings.Current.Save();
        string skippedText = skipped.Count > 0 ? $" Hoppade över {string.Join(", ", skipped)} (programmet var igång)." : "";
        Log.Info($"Automatisk veckorensning klar: {ByteSize.Format(freed)}, {deleted} filer.{skippedText}");
    }

    /// <summary>Finns uppgiften i Schemaläggaren?</summary>
    public static bool IsScheduled()
    {
        try
        {
            var (code, _) = Schtasks($"/Query /TN \"{TaskName}\"");
            return code == 0;
        }
        catch (Exception ex)
        {
            Log.Warning($"Schemaläggaren kunde inte frågas: {ex.Message}");
            return false;
        }
    }

    /// <summary>Lägger till eller tar bort uppgiften. Kastar ett fel med en svensk förklaring om det inte går.</summary>
    public static void Schedule(bool on)
    {
        if (!on)
        {
            if (IsScheduled())
            {
                var (delCode, delOut) = Schtasks($"/Delete /TN \"{TaskName}\" /F");
                if (delCode != 0)
                {
                    throw new InvalidOperationException(L.T("Uppgiften kunde inte tas bort ur Schemaläggaren: ", "The task could not be removed from Task Scheduler: ") + delOut.Trim());
                }
            }

            Log.Info("Automatisk veckorensning avstängd.");
            return;
        }

        string exe = Environment.ProcessPath ?? throw new InvalidOperationException(L.T("Hittar inte PcCleaner.exe.", "Cannot find PcCleaner.exe."));
        string xmlFile = Path.Combine(Path.GetTempPath(), "pccleaner-veckorensning.xml");
        File.WriteAllText(xmlFile, TaskXml(exe), System.Text.Encoding.Unicode);
        try
        {
            var (code, output) = Schtasks($"/Create /TN \"{TaskName}\" /XML \"{xmlFile}\" /F");
            if (code != 0)
            {
                throw new InvalidOperationException(L.T("Schemaläggaren godtog inte uppgiften: ", "Task Scheduler did not accept the task: ") + output.Trim());
            }
        }
        finally
        {
            try { File.Delete(xmlFile); } catch (IOException) { }
        }

        Log.Info($"Automatisk veckorensning påslagen ({exe}).");
    }

    /// <summary>
    /// Uppgiften som XML: varje söndag kl. 12, körs i efterhand om datorn var avstängd (StartWhenAvailable),
    /// även på batteri, högst en timme, bara när användaren är inloggad och utan förhöjd behörighet.
    /// </summary>
    private static string TaskXml(string exe)
    {
        string user = SecurityElement.Escape($"{Environment.UserDomainName}\\{Environment.UserName}");
        string start = SecurityElement.Escape(DateTime.Today.ToString("yyyy-MM-dd") + "T12:00:00");
        return $"""
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Description>{SecurityElement.Escape(L.T("Rensar tillfälliga filer och cache en gång i veckan (samma som Snabbrensa i PcCleaner). Stängs av under Inställningar i PcCleaner.", "Cleans temporary files and cache once a week (the same as Quick clean in PcCleaner). Turned off under Settings in PcCleaner."))}</Description>
  </RegistrationInfo>
  <Triggers>
    <CalendarTrigger>
      <StartBoundary>{start}</StartBoundary>
      <Enabled>true</Enabled>
      <ScheduleByWeek>
        <DaysOfWeek><Sunday /></DaysOfWeek>
        <WeeksInterval>1</WeeksInterval>
      </ScheduleByWeek>
    </CalendarTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <UserId>{user}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <ExecutionTimeLimit>PT1H</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>{SecurityElement.Escape(exe)}</Command>
      <Arguments>{Argument}</Arguments>
    </Exec>
  </Actions>
</Task>
""";
    }

    private static (int Code, string Output) Schtasks(string args)
    {
        var psi = new ProcessStartInfo("schtasks.exe", args)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("schtasks.exe kunde inte startas.");
        string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit(15000);
        return (p.ExitCode, output);
    }
}
