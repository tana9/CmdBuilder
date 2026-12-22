using System.ComponentModel;
using System.Windows.Threading;

using CmdBuilder.Application;
using CmdBuilder.Domain;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>編集中のジョブと選んでいる行。編集の確定と、元に戻す/やり直しを受け持つ。</summary>
public sealed partial class JobEditorViewModel : ObservableObject
{
    private readonly JobSession _session;
    private readonly DispatcherTimer _editTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };

    public JobEditorViewModel(JobSession session)
    {
        _session = session;
        _editTimer.Tick += (_, _) => Commit();
        RefreshWithState(UndoCommand, RedoCommand);
        Job = null!; // 直後の Show で入る
        Show(session.New());
    }

    [ObservableProperty] public partial JobViewModel Job { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial StepViewModel? SelectedStep { get; set; }

    /// <summary>画面から実行しているあいだは、実行している内容とずれないよう編集を止める。</summary>
    [ObservableProperty]
    public partial bool CanEdit { get; set; } = true;

    public bool HasSelection => SelectedStep != null;
    public int SelectedIndex => SelectedStep == null ? -1 : Job.Steps.IndexOf(SelectedStep);

    /// <summary>選んでいるすべての行。一覧の並び順。</summary>
    public IReadOnlyList<StepViewModel> SelectedSteps => [.. Job.Steps.Where(s => s.IsSelected || s == SelectedStep)];

    /// <summary>複数の行を選んでいるとき、どの行を編集しているかの説明。</summary>
    public string SelectionNote => SelectedSteps.Count < 2 ? ""
        : $"{SelectedSteps.Count}行を選んでいます。ここでの編集は「{SelectedStep?.ListName}」だけに反映されます。";

    // 入力が落ち着くのを待っている変更も、元に戻せる
    private bool CanUndo => CanEdit && (_editTimer.IsEnabled || _session.CanUndo);
    private bool CanRedo => CanEdit && !_editTimer.IsEnabled && _session.CanRedo;

    /// <summary>内容が確定したか、別のジョブに替わった。</summary>
    public event Action? Committed;

    /// <summary>内容、選択、編集できるかのどれかが変わった。</summary>
    public event Action? StateChanged;

    public void Show(Job job, int selectedIndex = 0)
    {
        _editTimer.Stop();
        if (Job != null)
        {
            Job.Edited -= RestartEditTimer;
            Job.SelectionChanged -= OnSelectionChanged;
        }
        Job = new JobViewModel(job);
        Job.Edited += RestartEditTimer;
        Job.SelectionChanged += OnSelectionChanged;
        SelectAt(selectedIndex);
        Committed?.Invoke();
        StateChanged?.Invoke();
    }

    /// <summary>この行だけを選ぶ。先頭の行の内容を編集欄に出す。</summary>
    public void Select(IReadOnlyList<StepViewModel> steps)
    {
        SelectedStep = steps.Count == 0 ? null : steps[0];
        foreach (var s in Job.Steps) s.IsSelected = steps.Contains(s);
    }

    /// <summary>この位置に一番近い行を選ぶ。</summary>
    public void SelectAt(int index) => Select(Job.Steps.Count == 0 ? [] : [Job.Steps[Math.Clamp(index, 0, Job.Steps.Count - 1)]]);

    partial void OnSelectedStepChanged(StepViewModel? oldValue, StepViewModel? newValue)
    {
        if (oldValue is { IsNew: true } && Job.Steps.Contains(oldValue))
        {
            oldValue.IsNew = false;
            RestartEditTimer(); // 控えていた問題を出すため、調べ直す
        }
        OnSelectionChanged();
    }

    // 先に一覧へ知らせる。逆にすると、まだ表示されていない行を選んだときに選択が空になる
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(SelectedStep) && SelectedStep is { IsSelected: false } step) Select([step]);
    }

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(SelectionNote));
        StateChanged?.Invoke();
    }

    partial void OnCanEditChanged(bool value) => StateChanged?.Invoke();

    // 入力が落ち着いたところを「元に戻す」の1単位にする
    private void RestartEditTimer()
    {
        _editTimer.Stop();
        _editTimer.Start();
        StateChanged?.Invoke();
    }

    public void Commit()
    {
        _editTimer.Stop();
        _session.Commit(Job.ToModel());
        Committed?.Invoke();
        StateChanged?.Invoke();
    }

    /// <summary>exeと作業フォルダーの場所だけを、この内容に合わせる。</summary>
    /// <param name="job">今のジョブの写しの、場所だけを直したもの。</param>
    /// <returns>変わった行の数。</returns>
    public int SetPaths(Job job)
    {
        var changed = 0;
        foreach (var (row, step) in Job.Steps.Zip(job.Steps))
        {
            if (row.Path == step.Path && row.WorkDir == step.WorkDir) continue;
            (row.Path, row.WorkDir) = (step.Path, step.WorkDir);
            changed++;
        }
        Commit();
        return changed;
    }

    /// <summary>入力中の内容まで確定した写し。</summary>
    public Job Snapshot()
    {
        Commit();
        return _session.Snapshot();
    }

    /// <summary>内容や選択が変わるたびに、コマンドの有効・無効を見直す。</summary>
    public void RefreshWithState(params IRelayCommand[] commands) => StateChanged += () =>
    {
        foreach (var c in commands) c.NotifyCanExecuteChanged();
    };

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => Restore(_session.Undo);

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => Restore(_session.Redo);

    private void Restore(Func<Job?> move)
    {
        Commit();
        if (move() is { } job) Show(job, SelectedIndex);
    }
}
