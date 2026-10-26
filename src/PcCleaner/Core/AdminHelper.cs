using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;

namespace PcCleaner.Core;

/// <summary>Kontrollerar och begär administratörsbehörighet.</summary>
public static class AdminHelper
{
    private const int ErrorCancelled = 1223;

    public static bool IsRunningAsAdmin
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>
    /// Startar om programmet med administratörsbehörighet. Returnerar false om
    /// användaren avbröt UAC-frågan, och då fortsätter det nuvarande fönstret.
    /// </summary>
    public static bool RestartAsAdmin()
    {
        string? exe = Environment.ProcessPath;
        if (exe is null)
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" });
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return false;
        }

        Application.Current.Shutdown();
        return true;
    }
}
