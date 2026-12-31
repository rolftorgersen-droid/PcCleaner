using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using PcCleaner.Core.SystemTools;

namespace PcCleaner.Core.Cleaning;

/// <summary>
/// Windows.old – den förra Windows-installationen som sparas efter en större uppgradering.
/// Filerna ägs av systemet, så borttagningen görs av Windows egen Diskrensning (cleanmgr).
/// </summary>
public sealed class PreviousWindowsTarget : CleanTarget
{
    private const string HandlerKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\Previous Installations";
    private const string FlagName = "StateFlags4242";
    private const int Run = 4242;

    public PreviousWindowsTarget()
        : base(
            ("Tidigare Windows-installation (Windows.old)", "Previous Windows installation (Windows.old)"),
            L.T("Sparas efter en större Windows-uppgradering, ofta 10–30 GB. Efter rensningen går det inte att gå tillbaka till den tidigare Windows-versionen. Windows Diskrensning visar ett eget fönster under tiden.", "Kept after a major Windows upgrade, often 10–30 GB. After cleaning, you cannot go back to the previous Windows version. Windows Disk Cleanup shows its own window while it works."),
            requiresAdmin: true,
            selectedByDefault: false)
    {
    }

    private static string Folder => Path.Combine(SystemDrive.Root, "Windows.old");

    private static string CleanMgr => Path.Combine(Environment.SystemDirectory, "cleanmgr.exe");

    public override bool IsAvailable => Directory.Exists(Folder) && File.Exists(CleanMgr);

    public override IReadOnlyList<string> Locations => [Folder];

    public override ScanResult Scan(CancellationToken ct)
    {
        long bytes = 0;
        int files = 0;
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        };

        foreach (var file in FileSystemSafety.Enumerate(() => new DirectoryInfo(Folder).EnumerateFiles("*", options)))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                bytes += file.Length;
                files++;
            }
            catch (Exception ex) when (FileSystemSafety.IsExpected(ex))
            {
                // Hoppa över filen i räkningen.
            }
        }

        // Även om inga filer gick att läsa finns mappen, så den ska kunna rensas.
        return new ScanResult(bytes, Math.Max(files, 1), SizeUnknown: bytes == 0);
    }

    public override CleanResult Clean(IProgress<int>? progress, CancellationToken ct)
    {
        long before = SystemDrive.FreeSpace();
        try
        {
            using (var key = Registry.LocalMachine.OpenSubKey(HandlerKey, writable: true))
            {
                if (key is null)
                {
                    Log.Warning("Diskrensningens hanterare för tidigare installationer saknas.");
                    return new CleanResult(0, 0, 1);
                }

                key.SetValue(FlagName, 2, RegistryValueKind.DWord);
            }

            using var process = Process.Start(new ProcessStartInfo(CleanMgr, $"/sagerun:{Run}") { UseShellExecute = false });
            if (process is null)
            {
                return new CleanResult(0, 0, 1);
            }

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
                        Log.Warning($"Diskrensningen kunde inte avbrytas: {ex.Message}");
                    }

                    break;
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or System.ComponentModel.Win32Exception)
        {
            Log.Warning($"Windows.old kunde inte rensas: {ex.Message}");
            return new CleanResult(0, 0, 1);
        }
        finally
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(HandlerKey, writable: true);
                key?.DeleteValue(FlagName, throwOnMissingValue: false);
            }
            catch (Exception)
            {
                // Inställningen är ofarlig om den blir kvar.
            }
        }

        long freed = Math.Max(0, SystemDrive.FreeSpace() - before);
        bool gone = !Directory.Exists(Folder);
        Log.Info($"Windows.old: {ByteSize.Format(freed)} frigjordes, mappen {(gone ? "borta" : "finns kvar")}.");
        return new CleanResult(freed, gone ? 1 : 0, gone ? 0 : 1);
    }
}
