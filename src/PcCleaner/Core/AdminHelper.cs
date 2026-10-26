using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;

namespace PcCleaner.Core;

/// <summary>Kontrollerar och begär administratörsbehörighet.</summary>
public static class AdminHelper
{
    /// <summary>Argument som talar om vilken sida som ska öppnas efter en omstart.</summary>
    public const string PageArgument = "--page";

    private const int ErrorCancelled = 1223;

    public static bool IsRunningAsAdmin { get; } = CheckIsAdmin();

    /// <summary>
    /// Startar om programmet med administratörsbehörighet och öppnar samma
    /// sida igen. Returnerar false om användaren avbröt UAC-frågan, och då
    /// fortsätter det nuvarande fönstret.
    /// </summary>
    public static bool RestartAsAdmin(string? page = null)
    {
        string? exe = Environment.ProcessPath;
        if (exe is null)
        {
            return false;
        }

        var startInfo = new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" };
        if (page is not null)
        {
            startInfo.Arguments = $"{PageArgument} \"{page}\"";
        }

        try
        {
            Process.Start(startInfo);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return false;
        }

        Application.Current.Shutdown();
        return true;
    }

    private static bool CheckIsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
