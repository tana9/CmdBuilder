using System.Collections.ObjectModel;

using CmdBuilder.Application;

using CommunityToolkit.Mvvm.ComponentModel;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>最近使った設定ファイルの一覧。</summary>
public sealed class RecentFilesViewModel(ISettingsStore settings) : ObservableObject
{
    private const int Limit = 10;

    /// <summary>新しい順。</summary>
    public ObservableCollection<string> Files { get; } = [.. settings.Load().RecentFiles.Take(Limit)];
    public bool HasFiles => Files.Count > 0;

    public void Add(string file)
    {
        RemoveFromList(file);
        Files.Insert(0, file);
        if (Files.Count > Limit) Files.RemoveAt(Limit);
        Save();
    }

    public void Remove(string file)
    {
        RemoveFromList(file);
        Save();
    }

    private void RemoveFromList(string file)
    {
        foreach (var f in Files.Where(f => f.Equals(file, StringComparison.OrdinalIgnoreCase)).ToList()) Files.Remove(f);
    }

    private void Save()
    {
        settings.Save(settings.Load() with { RecentFiles = [.. Files] });
        OnPropertyChanged(nameof(HasFiles));
    }
}
