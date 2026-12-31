using System.Diagnostics;
using System.IO;

namespace PcCleaner.Core.Cleaning;

/// <summary>
/// Windows egen komponentrensning (DISM /StartComponentCleanup). Tar bort gamla
/// versioner av systemfiler som ersatts av uppdateringar. Storleken går inte att
/// mäta i förväg, så den räknas ut från ledigt utrymme före och efter.
/// </summary>
public sealed class ComponentCleanupTarget : CleanTarget
{
    public ComponentCleanupTarget()
        : base(
            ("Windows komponentrensning", "Windows component cleanup"),
            L.T("Tar bort gamla versioner av systemfiler som ersatts av uppdateringar (Windows egen DISM-rensning). Brukar frigöra mest av allt, men tar 5–20 minuter. Installerade uppdateringar kan inte avinstalleras efteråt.", "Removes old versions of system files that have been replaced by updates (Windows' own DISM cleanup). Usually frees the most space, but takes 5–20 minutes. Installed updates cannot be uninstalled afterwards."),
            requiresAdmin: true,
            selectedByDefault: false)
    {
    }

    private static string DismPath => Path.Combine(Environment.SystemDirectory, "dism.exe");

    public override bool IsAvailable => File.Exists(DismPath);

    public override IReadOnlyList<string> Locations => [@"Windows\WinSxS (komponentlagret)"];

    public override ScanResult Scan(CancellationToken ct) => new(0, 1, SizeUnknown: true);

    public override CleanResult Clean(IProgress<int>? progress, CancellationToken ct)
    {
        long before = FreeSpace();

        var startInfo = new ProcessStartInfo(DismPath, "/Online /Cleanup-Image /StartComponentCleanup /English")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return new CleanResult(0, 0, 1);
        }

        // Utdata läses så att DISM inte fastnar när bufferten blir full.
        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        while (!process.WaitForExit(1000))
        {
            if (ct.IsCancellationRequested)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (Exception ex)
                {
                    Log.Warning($"DISM kunde inte avbrytas: {ex.Message}");
                }

                break;
            }
        }

        int exitCode = process.HasExited ? process.ExitCode : -1;
        Log.Info($"DISM komponentrensning avslutades med kod {exitCode}.");

        long freed = Math.Max(0, FreeSpace() - before);
        return exitCode == 0
            ? new CleanResult(freed, 1, 0)
            : new CleanResult(freed, 0, 1);
    }

    private static long FreeSpace()
    {
        try
        {
            string? root = Path.GetPathRoot(Environment.SystemDirectory);
            return root is null ? 0 : new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
