using System.Windows;
using System.Windows.Threading;
using PcCleaner.Core;
using PcCleaner.Dialogs;

namespace PcCleaner;

public partial class App : Application
{
    public App()
    {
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
        Dialog.Show("Något gick fel", $"{e.Exception.Message}\n\nMer information finns i loggen (Inställningar → Öppna loggmappen).", DialogKind.Error);
    }
}
