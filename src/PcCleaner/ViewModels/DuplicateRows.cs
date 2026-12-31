using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using PcCleaner.Core;
using PcCleaner.Core.Cleaning;
using PcCleaner.Core.Duplicates;
using PcCleaner.Mvvm;

namespace PcCleaner.ViewModels;

/// <summary>En grupp med likadana filer på sidan Dubbletter.</summary>
public sealed class DuplicateGroupViewModel : ObservableObject
{
    private readonly Action _changed;

    public DuplicateGroupViewModel(DuplicateGroup group, Action changed)
    {
        _changed = changed;
        FileSize = group.FileSize;
        Files = new ObservableCollection<DuplicateFileViewModel>(
            group.Files.Select((f, i) => new DuplicateFileViewModel(this, f, isSuggestedOriginal: i == 0)));
    }

    public long FileSize { get; }

    public ObservableCollection<DuplicateFileViewModel> Files { get; }

    public string Title =>
        L.T($"{Files.Count} likadana filer · {ByteSize.Format(FileSize)} per fil · {ByteSize.Format(FileSize * (Files.Count - 1))} kan frigöras", $"{Files.Count} identical files · {ByteSize.Format(FileSize)} per file · {ByteSize.Format(FileSize * (Files.Count - 1))} can be freed");

    /// <summary>Minst en fil i gruppen måste alltid vara omarkerad.</summary>
    public bool CanCheckMore => Files.Count(f => !f.IsChecked) > 1;

    /// <summary>Markerar alla utom den föreslagna, eller avmarkerar alla.</summary>
    public void MarkCopies(bool mark)
    {
        foreach (var file in Files)
        {
            file.SetChecked(false);
        }

        if (mark)
        {
            var keep = Files.FirstOrDefault(f => f.IsSuggestedOriginal) ?? Files[0];
            foreach (var file in Files.Where(f => f != keep))
            {
                file.SetChecked(true);
            }
        }

        Refresh();
    }

    public void Remove(DuplicateFileViewModel file)
    {
        Files.Remove(file);
        Refresh();
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Title));
        foreach (var file in Files)
        {
            file.RefreshState();
        }

        _changed();
    }
}

/// <summary>En fil i en grupp på sidan Dubbletter.</summary>
public sealed class DuplicateFileViewModel : ObservableObject
{
    private readonly DuplicateGroupViewModel _group;
    private bool _isChecked;

    public DuplicateFileViewModel(DuplicateGroupViewModel group, FileItem file, bool isSuggestedOriginal)
    {
        _group = group;
        FullPath = file.Path;
        ModifiedText = file.Modified.ToString("yyyy-MM-dd");
        IsSuggestedOriginal = isSuggestedOriginal;
        ShowCommand = new RelayCommand(ShowInExplorer);
    }

    public string FullPath { get; }

    public string Name => Path.GetFileName(FullPath);

    public string Folder => Path.GetDirectoryName(FullPath) ?? "";

    public string ModifiedText { get; }

    /// <summary>Den som troligast är originalet.</summary>
    public bool IsSuggestedOriginal { get; }

    public RelayCommand ShowCommand { get; }

    /// <summary>Markerad för att flyttas till papperskorgen. Den sista omarkerade i en grupp går inte att markera.</summary>
    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (value != _isChecked && (!value || _group.CanCheckMore))
            {
                _isChecked = value;
            }

            _group.Refresh();
        }
    }

    public bool CanCheck => _isChecked || _group.CanCheckMore;

    public string CheckToolTip => CanCheck
        ? L.T("Markera för att flytta filen till papperskorgen", "Select to move the file to the Recycle Bin")
        : L.T("Minst en av filerna behålls alltid", "At least one of the files is always kept");

    internal void SetChecked(bool value) => _isChecked = value;

    internal void RefreshState()
    {
        OnPropertyChanged(nameof(IsChecked));
        OnPropertyChanged(nameof(CanCheck));
        OnPropertyChanged(nameof(CheckToolTip));
    }

    private void ShowInExplorer()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{FullPath}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning($"Utforskaren kunde inte öppnas: {ex.Message}");
        }
    }
}
