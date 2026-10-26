using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace PcCleaner.Core.Programs;

/// <summary>Startar ett programs egen avinstallation.</summary>
public static partial class Uninstaller
{
    private const int ErrorCancelled = 1223;

    /// <summary>
    /// Kör avinstallationen och väntar tills den är klar. Returnerar false om
    /// användaren avbröt UAC-frågan.
    /// </summary>
    public static async Task<bool> RunAsync(InstalledProgram program)
    {
        if (program.UninstallCommand is not { } command)
        {
            return false;
        }

        try
        {
            using var process = Process.Start(CreateStartInfo(command));
            if (process is not null)
            {
                await process.WaitForExitAsync();
            }

            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return false;
        }
    }

    /// <summary>
    /// Delar upp kommandot i programfil och argument. Registret innehåller både
    /// citerade och ociterade sökvägar, och MSI-paket som ibland pekar på
    /// "reparera" (/I) i stället för "ta bort" (/X).
    /// </summary>
    public static ProcessStartInfo CreateStartInfo(string command)
    {
        command = command.Trim();

        var msiProductCode = MsiProductCode().Match(command);
        if (command.Contains("msiexec", StringComparison.OrdinalIgnoreCase) && msiProductCode.Success)
        {
            return Shell("msiexec.exe", $"/X{msiProductCode.Value}");
        }

        if (command.StartsWith('"'))
        {
            int end = command.IndexOf('"', 1);
            return end < 0
                ? Shell(command.Trim('"'), "")
                : Shell(command[1..end], command[(end + 1)..].Trim());
        }

        int exe = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe >= 0)
        {
            int split = exe + ".exe".Length;
            return Shell(command[..split], command[split..].Trim());
        }

        int space = command.IndexOf(' ');
        return space < 0
            ? Shell(command, "")
            : Shell(command[..space], command[(space + 1)..].Trim());
    }

    // Skalet behövs för att Windows ska kunna fråga om administratörsbehörighet.
    private static ProcessStartInfo Shell(string file, string arguments) =>
        new(file, arguments) { UseShellExecute = true };

    [GeneratedRegex(@"\{[0-9A-Fa-f\-]{36}\}")]
    private static partial Regex MsiProductCode();
}
