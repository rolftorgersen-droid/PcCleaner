using PcCleaner.Core.Programs;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>En rad i listan över programuppdateringar.</summary>
public sealed class PackageUpdateItem : ObservableObject
{
    private bool _isSelected = true;
    private string _status = "";

    public PackageUpdateItem(PackageUpdate package)
    {
        Package = package;
    }

    public PackageUpdate Package { get; }

    public string Name => Package.Name;

    public string Id => Package.Id;

    public string Version => Package.Version;

    public string Available => Package.Available;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    /// <summary>Uppdateringen har provats men misslyckades (programmet är fortfarande gammalt).</summary>
    public bool Failed { get; set; }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }
}
