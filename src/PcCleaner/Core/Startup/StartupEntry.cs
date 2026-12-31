namespace PcCleaner.Core.Startup;

/// <summary>Var en autostartpost är registrerad.</summary>
public enum StartupSource
{
    /// <summary>Registret, bara för den här användaren.</summary>
    UserRegistry,

    /// <summary>Registret, för alla användare (64-bitarsprogram).</summary>
    MachineRegistry,

    /// <summary>Registret, för alla användare (32-bitarsprogram).</summary>
    MachineRegistry32,

    /// <summary>Autostartmappen i användarens Startmeny.</summary>
    UserFolder,

    /// <summary>Den gemensamma autostartmappen för alla användare.</summary>
    CommonFolder,

    /// <summary>En schemalagd uppgift som startar vid inloggning.</summary>
    ScheduledTask,

    /// <summary>En Microsoft Store-app som får starta vid inloggning.</summary>
    StoreApp,
}

/// <summary>Ett program som startar automatiskt när du loggar in.</summary>
/// <param name="ApprovalName">
/// Registret och autostartmappen: namnet Windows använder för att komma ihåg om posten är avstängd.
/// Schemalagd uppgift: uppgiftens fullständiga sökväg. Store-app: paketfamilj och uppgifts-id ("familj|id").
/// </param>
/// <param name="FilePath">Programfilen eller genvägen, om den gick att hitta.</param>
/// <param name="IsBroken">Programfilen som posten pekar på finns inte längre.</param>
/// <param name="IsLocked">Posten styrs av en administratör eller princip och kan inte ändras.</param>
public sealed record StartupEntry(
    string Name,
    string Command,
    StartupSource Source,
    string ApprovalName,
    bool IsEnabled,
    string? Publisher,
    string? FilePath,
    bool IsBroken = false,
    bool IsLocked = false)
{
    /// <summary>Gäller alla användare och kan därför bara ändras som administratör.</summary>
    public bool IsMachineWide => Source is StartupSource.MachineRegistry or StartupSource.MachineRegistry32 or StartupSource.CommonFolder;

    /// <summary>Trasiga poster kan tas bort (Store-appar tas bort genom att avinstallera appen).</summary>
    public bool CanRemove => IsBroken && Source != StartupSource.StoreApp;

    public string LocationText => Source switch
    {
        StartupSource.UserRegistry => L.T("Registret · din användare", "Registry · your user"),
        StartupSource.MachineRegistry or StartupSource.MachineRegistry32 => L.T("Registret · alla användare", "Registry · all users"),
        StartupSource.UserFolder => L.T("Autostartmappen · din användare", "Startup folder · your user"),
        StartupSource.CommonFolder => L.T("Autostartmappen · alla användare", "Startup folder · all users"),
        StartupSource.ScheduledTask => L.T("Schemalagd uppgift", "Scheduled task"),
        StartupSource.StoreApp => L.T("Microsoft Store-app", "Microsoft Store app"),
        _ => "",
    };
}
