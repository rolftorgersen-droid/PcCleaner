using PcCleaner.Core;
using PcCleaner.Core.DiskAnalysis;

namespace PcCleaner.ViewModels;

/// <summary>En rad i diskanalysen: en mapp eller en fil.</summary>
public sealed class DiskEntry
{
    public DiskEntry(string name, string fullPath, long size, double percent, FolderNode? folder, int files, DateTime? modified, string? location = null)
    {
        Name = name;
        FullPath = fullPath;
        Size = size;
        Percent = percent;
        Folder = folder;
        Files = files;
        Modified = modified;
        Location = location ?? "";
    }

    public string Name { get; }

    public string FullPath { get; }

    public long Size { get; }

    /// <summary>Andel av mappen som visas, 0–100.</summary>
    public double Percent { get; }

    /// <summary>Mappen i analysen, eller null för en fil.</summary>
    public FolderNode? Folder { get; }

    public bool IsFolder => Folder is not null;

    public int Files { get; }

    public DateTime? Modified { get; }

    /// <summary>Mappen filen ligger i (i listan över största filer).</summary>
    public string Location { get; }

    public bool HasLocation => Location.Length > 0;

    public string Glyph => IsFolder ? "\uE8B7" : "\uE8A5";

    public string SizeText => ByteSize.Format(Size);

    public string PercentText => Percent >= 0.1 ? L.T($"{Percent:0.#} %", $"{Percent:0.#}%") : "";

    public string FilesText => IsFolder ? (Folder!.Inaccessible ? L.T("Ingen behörighet", "No permission") : $"{Files:N0}") : "";

    public string ModifiedText => Modified?.ToString("yyyy-MM-dd") ?? "";
}
