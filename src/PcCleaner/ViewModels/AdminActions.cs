using PcCleaner.Core;
using PcCleaner.Dialogs;

namespace PcCleaner.ViewModels;

/// <summary>Omstart som administratör, med besked om användaren säger nej i Windows fråga.</summary>
public static class AdminActions
{
    public static void Restart(string page)
    {
        if (!AdminHelper.RestartAsAdmin(page))
        {
            Log.Info("Omstart som administratör avbröts.");
            Dialog.Show(
                L.T("Omstarten avbröts", "The restart was cancelled"),
                L.T("Windows fick inte behörighet att starta PcCleaner som administratör, så programmet fortsätter som vanlig användare. Klicka på knappen igen och välj Ja i Windows fråga om du vill försöka igen.", "Windows was not given permission to start PcCleaner as administrator, so the program continues as a standard user. Click the button again and choose Yes in the Windows prompt if you want to try again."),
                DialogKind.Info);
        }
    }
}
