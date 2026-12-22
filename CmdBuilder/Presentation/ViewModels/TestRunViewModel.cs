using System.ComponentModel;
using System.IO;
using System.Windows.Threading;

using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Domain.Generation;
using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>ステップを、テスト用か本番の引数で画面から動かし、進み具合とログを見せる。</summary>
public sealed partial class TestRunViewModel : ObservableObject
{
    private readonly JobEditorViewModel _editor;
    private readonly JobSession _session;
    private readonly ITestRunner _runner;
    private readonly IssueDialogs _issues;
    private readonly IDialogService _dialogs;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

    public TestRunViewModel(JobEditorViewModel editor, JobSession session, ITestRunner runner, IssueDialogs issues,
        TestProgressViewModel progress, IDialogService dialogs)
    {
        Progress = progress;
        (_editor, _session, _runner, _issues, _dialogs) = (editor, session, runner, issues, dialogs);
        editor.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(editor.Job)) progress.Clear(); };
        editor.RefreshWithState(TestSelectedCommand, TestAllCommand, RunSelectedCommand, RunAllCommand);
    }

    public TestProgressViewModel Progress { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(TestSelectedCommand), nameof(TestAllCommand), nameof(RunSelectedCommand), nameof(RunAllCommand), nameof(CancelRunCommand))]
    public partial bool IsRunning { get; private set; }

    private IEnumerable<StepViewModel> Selected => _editor.SelectedSteps.Where(s => s.IsExe);
    private IEnumerable<StepViewModel> All => _editor.Job.Steps.Where(s => s.IsExe && s.Enabled);

    private bool CanRunSelected => !IsRunning && Selected.Any();
    private bool CanRunAll => !IsRunning && All.Any();

    // 長いログを文字列で持って差し替えると遅いため、追記だけを画面に伝える
    public event Action<string>? LogAppended;

    /// <summary>実行を始めるので、前のログを消す。</summary>
    public event Action? LogCleared;

    partial void OnIsRunningChanged(bool value) => _editor.CanEdit = !value;

    [RelayCommand(CanExecute = nameof(CanRunSelected))]
    private Task TestSelected() => RunAsync(Selected, testArgs: true);

    [RelayCommand(CanExecute = nameof(CanRunAll))]
    private Task TestAll() => RunAsync(All, testArgs: true);

    /// <summary>選んだ行を、本番の引数で動かす。</summary>
    [RelayCommand(CanExecute = nameof(CanRunSelected))]
    private Task RunSelected() => RunAsync(Selected, testArgs: false);

    /// <summary>有効な行すべてを、本番の引数で動かす。</summary>
    [RelayCommand(CanExecute = nameof(CanRunAll))]
    private Task RunAll() => RunAsync(All, testArgs: false);

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void CancelRun() => _runner.Cancel();

    private async Task RunAsync(IEnumerable<StepViewModel> targets, bool testArgs)
    {
        // 確認した内容と実行する内容がずれないよう、この時点の写しで進める
        var rows = _editor.Job.Steps;
        var job = _editor.Job.ToModel();
        // 画面から動かすcmdは一時フォルダーで動くので、相対パスのままでは届かない
        if (_session.FileFolder is { } folder) PathConverter.Convert(job, path => PathConverter.Expand(path, folder));
        var steps = targets.Select(s => job.Steps[rows.IndexOf(s)]).ToList();

        IsRunning = true;
        try
        {
            _editor.Commit();
            if (await _issues.ConfirmRunAsync(job, steps, testArgs)) await ExecuteAsync(job, steps, rows, testArgs);
        }
        catch (Exception ex) when (ex.IsFileError || ex is Win32Exception)
        {
            _dialogs.ShowError("実行を始められませんでした。\n" + ex.Message);
        }
        finally
        {
            IsRunning = false;
        }
    }

    private async Task ExecuteAsync(Job job, List<Step> steps, IReadOnlyList<StepViewModel> rows, bool testArgs)
    {
        foreach (var s in rows) s.Status = "";
        LogCleared?.Invoke();
        LogAppended?.Invoke(testArgs ? "---- テスト引数で実行 ----" : "---- 本番の引数で実行 ----");
        Progress.Start(steps.Count);
        try
        {
            var code = await _runner.RunAsync(CmdGenerator.GenerateRun(job, steps, testArgs),
                line => _dispatcher.BeginInvoke(() => ShowLine(rows, line)));
            await Dispatcher.Yield(DispatcherPriority.Background); // 届いている出力を先に出しきる
            LogAppended?.Invoke($"---- 実行が終わりました (終了コード {code}) ----");
        }
        finally { Progress.Finish(rows); }
    }

    private void ShowLine(IReadOnlyList<StepViewModel> rows, string line)
    {
        var output = TestOutput.Parse(line);
        if (output.Log != null) LogAppended?.Invoke(output.Log);
        if (output.Progress is { Index: >= 0 } p && p.Index < rows.Count) Progress.Apply(rows[p.Index], p);
    }
}
