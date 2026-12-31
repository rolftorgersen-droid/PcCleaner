namespace PcCleaner.Core.Programs;

/// <summary>Vilken sorts program det är.</summary>
public enum ProgramKind
{
    /// <summary>Ett vanligt skrivbordsprogram, från Windows lista över installerade program.</summary>
    Desktop,

    /// <summary>En app från Microsoft Store (eller annan paketerad app).</summary>
    Store,
}

/// <summary>Ett installerat program, så som det står i Windows lista över program.</summary>
public sealed record InstalledProgram(
    string Name,
    string? Publisher,
    string? Version,
    DateTime? InstallDate,
    long? SizeBytes,
    string? UninstallCommand,
    string? InstallLocation,
    bool IsPerUser,
    ProgramKind Kind = ProgramKind.Desktop,
    string? PackageFullName = null)
{
    public bool CanUninstall => Kind == ProgramKind.Store
        ? !string.IsNullOrEmpty(PackageFullName)
        : !string.IsNullOrWhiteSpace(UninstallCommand);

    public bool HasInstallLocation => !string.IsNullOrWhiteSpace(InstallLocation);

    public string SizeText => SizeBytes is long bytes ? ByteSize.Format(bytes) : "";

    public string KindText => Kind == ProgramKind.Store ? L.T("Store-app", "Store app") : "Program";
}
