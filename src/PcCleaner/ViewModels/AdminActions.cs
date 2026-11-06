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
                "Omstarten avbröts",
                "Windows fick inte behörighet att starta PcCleaner som administratör, så programmet fortsätter som vanlig användare. Klicka på knappen igen och välj Ja i Windows fråga om du vill försöka igen.",
                DialogKind.Info);
        }
    }
}
