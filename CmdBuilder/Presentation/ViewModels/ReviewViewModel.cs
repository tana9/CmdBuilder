using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Domain.Generation;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>編集に合わせて、生成されるcmdと問題を見せる。</summary>
public sealed partial class ReviewViewModel : ObservableObject
{
    // これより早く終わるときは、途中の結果を出さない(表示がちらつくため)
    private static readonly TimeSpan QuickEnough = TimeSpan.FromMilliseconds(200);

    private const string IssueTitle = "問題";

    private readonly JobEditorViewModel _editor;
    private readonly JobInspector _inspector;
    private JobViewModel? _shownJob;
    private List<StepViewModel> _shownRows = [];
    private IReadOnlyList<LineRange> _stepLines = [];
    private bool _revealAfterRefresh;
    private int _version;

    public ReviewViewModel(JobEditorViewModel editor, JobInspector inspector)
    {
        (_editor, _inspector) = (editor, inspector);
        editor.Committed += Refresh;
        editor.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(editor.SelectedStep)) ShowSelection(); };
        Refresh();
    }

    [ObservableProperty] public partial string Preview { get; private set; } = "";

    /// <summary>選んでいる行にあたる、生成されるcmdの部分。</summary>
    [ObservableProperty] public partial CodeLines? SelectedLines { get; private set; }

    /// <summary>件数の説明。バッジの数字だけでは伝わらない人のために、吹き出しと読み上げに使う。</summary>
    [ObservableProperty] public partial string IssueSummary { get; private set; } = IssueTitle;

    [ObservableProperty] public partial int ErrorCount { get; private set; }
    [ObservableProperty] public partial int WarningCount { get; private set; }

    /// <summary>ファイルがあるかを調べている途中か。</summary>
    [ObservableProperty] public partial bool IsChecking { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<IssueViewModel> Issues { get; private set; } = [];

    /// <summary>問題があるか。調べている途中で消えたり出たりしないよう、終わってから下ろす。</summary>
    [ObservableProperty] public partial bool HasIssues { get; private set; }

    /// <summary>行が選ばれたので、<see cref="SelectedLines"/> が見える所まで動かしてほしい。</summary>
    public event EventHandler? RevealRequested;

    private void ShowSelection()
    {
        // 別の内容に替わる途中。開いた直後は、先頭の「処理の流れ」を見せたままにする
        if (_shownJob != _editor.Job) return;
        MarkSelection();
        _revealAfterRefresh = SelectedLines == null && _editor.HasSelection; // 追加したばかりの行は、まだcmdにない
        if (SelectedLines != null) RevealRequested?.Invoke(this, EventArgs.Empty);
    }

    private void MarkSelection()
    {
        var index = _editor.SelectedStep is { } step ? _shownRows.IndexOf(step) : -1;
        SelectedLines = index < 0 ? null : new(_stepLines[index].First, _stepLines[index].Count);
    }

    private void ShowCmd(Job job, List<StepViewModel> rows)
    {
        var cmd = CmdGenerator.GenerateWithLines(job);
        var (sameJob, wasFirst) = (_shownJob == _editor.Job, SelectedLines?.First);
        var added = _revealAfterRefresh;
        (_shownJob, _shownRows, _stepLines, _revealAfterRefresh) = (_editor.Job, rows, cmd.StepLines, false);
        Preview = cmd.Text;
        MarkSelection();
        // 前の行が増減して位置がずれたときも、見失わないようにする
        if (sameJob && SelectedLines != null && (added || (wasFirst != null && wasFirst != SelectedLines.First))) RevealRequested?.Invoke(this, EventArgs.Empty);
    }

    private async void Refresh()
    {
        var rows = _editor.Job.Steps.ToList();
        var job = _editor.Job.ToModel();
        ShowCmd(job, rows);

        var version = ++_version;
        var check = _inspector.CheckAsync(job);
        // 応答の遅い共有フォルダーを待つ間も、前の結果を出したままにしない
        await ((Task)check).WaitAsync(QuickEnough).ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        if (!check.IsCompleted && version == _version)
            ShowIssues(job, rows, _inspector.CheckWithoutFiles(job), checking: true);

        var issues = await check;
        if (version == _version) ShowIssues(job, rows, issues, checking: false); // 待つ間に編集されたら、新しいほうに任せる
    }

    private void ShowIssues(Job job, List<StepViewModel> rows, List<Issue> found, bool checking)
    {
        List<Issue> issues = [.. found.Where(i => i.Step == null || !rows[job.Steps.IndexOf(i.Step)].IsNew)];
        ErrorCount = issues.Count(i => i.Severity == Severity.Error);
        WarningCount = issues.Count(i => i.Severity == Severity.Warning);
        IsChecking = checking;
        IssueSummary = IssueTitle + CountText() + (checking ? " ファイルを確認中..." : "");
        Issues = [.. issues.OrderBy(i => i.Severity).Select(i => new IssueViewModel(i.Text, i.Severity, i.Step == null ? -1 : job.Steps.IndexOf(i.Step)))];
        HasIssues = issues.Count > 0 || (checking && HasIssues);
        for (var n = 0; n < rows.Count; n++) rows[n].Issues = new StepIssues(issues.Where(i => i.Step == job.Steps[n]));
    }

    private string CountText()
    {
        List<string> parts = [];
        if (ErrorCount > 0) parts.Add($"エラー {ErrorCount}");
        if (WarningCount > 0) parts.Add($"注意 {WarningCount}");
        return parts.Count == 0 ? "" : $" ({string.Join("・", parts)})";
    }

    [RelayCommand]
    private void GoToIssue(IssueViewModel? issue)
    {
        if (issue is { StepIndex: >= 0 } && issue.StepIndex < _editor.Job.Steps.Count) _editor.SelectAt(issue.StepIndex);
    }
}
