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
}

/// <summary>Ett program som startar automatiskt när du loggar in.</summary>
/// <param name="ApprovalName">Namnet Windows använder för att komma ihåg om posten är avstängd.</param>
/// <param name="FilePath">Programfilen eller genvägen, om den gick att hitta.</param>
public sealed record StartupEntry(
    string Name,
    string Command,
    StartupSource Source,
    string ApprovalName,
    bool IsEnabled,
    string? Publisher,
    string? FilePath)
{
    /// <summary>Gäller alla användare och kan därför bara ändras som administratör.</summary>
    public bool IsMachineWide => Source is StartupSource.MachineRegistry or StartupSource.MachineRegistry32 or StartupSource.CommonFolder;

    public string LocationText => Source switch
    {
        StartupSource.UserRegistry => "Registret · din användare",
        StartupSource.MachineRegistry or StartupSource.MachineRegistry32 => "Registret · alla användare",
        StartupSource.UserFolder => "Autostartmappen · din användare",
        StartupSource.CommonFolder => "Autostartmappen · alla användare",
        _ => "",
    };
}
