using System.Diagnostics;
using System.IO;
using System.Text;

namespace PcCleaner.Core.Programs;

/// <summary>Ett installerat program som har en nyare version i winget.</summary>
public sealed record PackageUpdate(string Name, string Id, string Version, string Available, string Source);

/// <summary>Resultatet av en uppdatering.</summary>
public sealed record WingetResult(bool Success, string Message);

/// <summary>
/// Windows Pakethanterare (winget), som följer med Windows 10 och 11 via Appinstalleraren.
/// Används för att hitta och installera nyare versioner av installerade program.
/// </summary>
public static class Winget
{
    private const string Agreements = "--accept-source-agreements --disable-interactivity";

    /// <summary>Var winget.exe finns, eller null om det inte är installerat.</summary>
    public static string? ExePath
    {
        get
        {
            string alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "winget.exe");
            if (File.Exists(alias))
            {
                return alias;
            }

            foreach (string dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                try
                {
                    string candidate = Path.Combine(dir.Trim(), "winget.exe");
                    if (dir.Length > 0 && File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch (ArgumentException)
                {
                    // Ogiltig post i PATH.
                }
            }

            return null;
        }
    }

    public static bool IsAvailable => ExePath is not null;

    /// <summary>Program som har en nyare version. Kastar ett fel med begriplig text om winget inte svarar.</summary>
    public static async Task<IReadOnlyList<PackageUpdate>> GetUpdatesAsync(CancellationToken ct)
    {
        var (exitCode, output) = await RunAsync($"upgrade {Agreements}", TimeSpan.FromMinutes(3), ct);
        var updates = ParseTable(output);
        if (updates.Count == 0 && exitCode != 0 && !output.Contains("----", StringComparison.Ordinal))
        {
            Log.Warning($"winget upgrade avslutades med kod {exitCode:X}: {LastLine(output)}");
        }

        Log.Info($"winget: {updates.Count} program kan uppdateras.");
        return updates;
    }

    /// <summary>Uppdaterar ett program tyst. Vissa installationsprogram frågar ändå om administratörsbehörighet.</summary>
    public static async Task<WingetResult> UpgradeAsync(PackageUpdate package, CancellationToken ct)
    {
        string args = $"upgrade --id \"{package.Id}\" --exact --silent --accept-package-agreements {Agreements}";
        if (!string.IsNullOrWhiteSpace(package.Source))
        {
            args += $" --source \"{package.Source}\"";
        }

        var (exitCode, output) = await RunAsync(args, TimeSpan.FromMinutes(30), ct);
        Log.Info($"winget upgrade {package.Id}: kod {exitCode:X}");
        return exitCode == 0
            ? new WingetResult(true, L.T($"Uppdaterat till {package.Available}", $"Updated to {package.Available}"))
            : new WingetResult(false, L.T($"Misslyckades: {LastLine(output)}", $"Failed: {LastLine(output)}"));
    }

    private static async Task<(int ExitCode, string Output)> RunAsync(string arguments, TimeSpan timeout, CancellationToken ct)
    {
        string exe = ExePath ?? throw new InvalidOperationException(
            L.T("Windows Pakethanterare (winget) finns inte på datorn. Den följer med Appinstalleraren från Microsoft Store.", "Windows Package Manager (winget) is not on this computer. It comes with App Installer from Microsoft Store."));

        var startInfo = new ProcessStartInfo(exe, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException(L.T("winget kunde inte startas.", "winget could not be started."));
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        var stdout = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeoutCts.Token);
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
            return (process.ExitCode, await stdout + await stderr);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception ex)
            {
                Log.Warning($"winget kunde inte stoppas: {ex.Message}");
            }

            if (ct.IsCancellationRequested)
            {
                throw;
            }

            throw new TimeoutException(L.T("winget svarade inte i tid. Försök igen om en stund.", "winget did not respond in time. Try again in a while."));
        }
    }

    /// <summary>
    /// Läser winget-tabellen. Rubrikerna är på datorns språk, så kolumnerna hittas
    /// via raden med streck och var rubrikorden börjar.
    /// </summary>
    public static IReadOnlyList<PackageUpdate> ParseTable(string output)
    {
        // winget skriver förloppstecken med \r före tabellen; bara det sista på varje rad gäller.
        var lines = output.Replace("\r\n", "\n").Split('\n')
            .Select(l => l.Contains('\r') ? l[(l.LastIndexOf('\r') + 1)..] : l)
            .Select(l => l.TrimEnd())
            .ToList();

        int separator = lines.FindIndex(l => l.Length >= 10 && l.All(c => c == '-'));
        if (separator < 1)
        {
            return [];
        }

        string header = lines[separator - 1];
        var starts = new List<int>();
        for (int i = 0; i < header.Length; i++)
        {
            if (header[i] != ' ' && (i == 0 || header[i - 1] == ' '))
            {
                starts.Add(i);
            }
        }

        if (starts.Count < 4)
        {
            return [];
        }

        var updates = new List<PackageUpdate>();
        for (int row = separator + 1; row < lines.Count; row++)
        {
            string line = lines[row];
            if (line.Length == 0)
            {
                break;
            }

            if (line.Length <= starts[3])
            {
                continue;
            }

            string Column(int index)
            {
                int start = starts[index];
                if (start >= line.Length)
                {
                    return "";
                }

                int end = index + 1 < starts.Count ? Math.Min(starts[index + 1], line.Length) : line.Length;
                return line[start..end].Trim();
            }

            string name = Column(0);
            string id = Column(1);
            string version = Column(2);
            string available = Column(3);
            string source = starts.Count > 4 ? Column(4) : "";

            // Raden måste se ut som ett paket; sammanfattningsrader och annat hoppas över.
            if (name.Length == 0 || id.Length == 0 || id.Contains(' ') || version.Length == 0 || available.Length == 0 ||
                available.Contains(' '))
            {
                continue;
            }

            updates.Add(new PackageUpdate(name, id, version, available, source));
        }

        return updates;
    }

    private static string LastLine(string output) =>
        output.Replace("\r", "\n").Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0 && !l.All(c => c is '-' or '\\' or '|' or '/' or ' ' or '█' or '▒')) ?? L.T("okänt fel", "unknown error");
}
