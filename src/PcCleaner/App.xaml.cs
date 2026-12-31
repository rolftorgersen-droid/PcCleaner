using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using PcCleaner.Core;
using PcCleaner.Dialogs;

namespace PcCleaner;

public partial class App : Application
{
    public App()
    {
        // På engelska visas tal med engelska regler (t.ex. 1.5 GB). På svenska gäller datorns egna inställningar som förut.
        if (L.IsEnglish)
        {
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = L.Culture;
            CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = L.Culture;
        }

        // Titelraden i temats gröna färger (alla fönster).
        ThemedTitleBar.AnvandForAllaFonster("AccentSoftBrush", "TextBrush", "AccentBrush", morkt: false);
        Log.Info($"PcCleaner {AppInfo.Version} startar ({(AdminHelper.IsRunningAsAdmin ? "administratör" : "vanlig användare")}, {Environment.OSVersion.VersionString}).");

        DispatcherUnhandledException += OnUnhandledException;

        // Fel utanför gränssnittet loggas, så att de går att felsöka.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error("Ohanterat fel", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("Fel i bakgrundsuppgift", e.Exception);
            e.SetObserved();
        };
    }

    /// <summary>
    /// Startad av Schemaläggaren med --autorensa: rensa tyst och avsluta utan att visa något fönster.
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        if (e.Args.Any(a => string.Equals(a, Core.Cleaning.AutoClean.Argument, StringComparison.OrdinalIgnoreCase)))
        {
            StartupUri = null;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                Core.Cleaning.AutoClean.RunQuiet();
            }
            catch (Exception ex)
            {
                Log.Error("Automatisk veckorensning misslyckades", ex);
            }

            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        Log.Error("Fel i gränssnittet", e.Exception);
        Dialog.Show(L.T("Något gick fel", "Something went wrong"), L.T($"{e.Exception.Message}\n\nMer information finns i loggen (Inställningar → Öppna loggmappen).", $"{e.Exception.Message}\n\nMore information is in the log (Settings → Open log folder)."), DialogKind.Error);
    }
}
