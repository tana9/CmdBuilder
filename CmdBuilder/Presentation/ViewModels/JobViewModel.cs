using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

using CmdBuilder.Domain;

using CommunityToolkit.Mvvm.ComponentModel;

namespace CmdBuilder.Presentation.ViewModels;

public sealed partial class JobViewModel : ObservableObject
{
    [ObservableProperty] public partial string LogDir { get; set; }

    public ObservableCollection<StepViewModel> Steps { get; }

    /// <summary>保存の対象になる内容が変わった。</summary>
    public event Action? Edited;

    public event Action? SelectionChanged;

    public JobViewModel(Job job)
    {
        LogDir = job.LogDir;
        Steps = [.. job.Steps.Select(StepViewModel.From)];
        PropertyChanged += (_, _) => Edited?.Invoke();
        Steps.CollectionChanged += OnStepsChanged;
        foreach (var s in Steps) s.PropertyChanged += OnStepChanged;
        Renumber();
    }

    /// <summary>ステップの並びは <see cref="Steps"/> と同じになる。</summary>
    public Job ToModel()
    {
        var job = new Job { LogDir = LogDir };
        job.Steps.AddRange(Steps.Select(s => s.ToModel()));
        return job;
    }

    private void Renumber()
    {
        foreach (var (row, (step, no)) in Steps.Zip(ToModel().NumberedSteps())) row.Number = step.IsExe ? $"[{no}]" : "";
    }

    private void OnStepsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Move)
        {
            foreach (StepViewModel s in e.OldItems ?? Array.Empty<StepViewModel>()) s.PropertyChanged -= OnStepChanged;
            foreach (StepViewModel s in e.NewItems ?? Array.Empty<StepViewModel>()) s.PropertyChanged += OnStepChanged;
        }
        Renumber();
        Edited?.Invoke();
    }

    private void OnStepChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StepViewModel.IsSelected)) SelectionChanged?.Invoke();
        if (e.PropertyName is nameof(StepViewModel.IsSelected) or nameof(StepViewModel.Status) or nameof(StepViewModel.Issues) or nameof(StepViewModel.Number)) return;
        if (e.PropertyName == nameof(StepViewModel.IsExe)) Renumber();
        if (sender is StepViewModel step) step.IsNew = false;
        Edited?.Invoke();
    }
}
