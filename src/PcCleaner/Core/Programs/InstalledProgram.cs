namespace PcCleaner.Core.Programs;

/// <summary>Ett installerat program, så som det står i Windows lista över program.</summary>
public sealed record InstalledProgram(
    string Name,
    string? Publisher,
    string? Version,
    DateTime? InstallDate,
    long? SizeBytes,
    string? UninstallCommand,
    string? InstallLocation,
    bool IsPerUser)
{
    public bool CanUninstall => !string.IsNullOrWhiteSpace(UninstallCommand);

    public bool HasInstallLocation => !string.IsNullOrWhiteSpace(InstallLocation);

    public string SizeText => SizeBytes is long bytes ? ByteSize.Format(bytes) : "";
}
