using System.Diagnostics;
using System.Windows.Threading;

using CmdBuilder.Application;

using CommunityToolkit.Mvvm.ComponentModel;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>テストの進み具合と、かかった時間。</summary>
public sealed partial class TestProgressViewModel : ObservableObject
{
    private const string Running = "実行中";

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly Stopwatch _total = new(), _step = new();
    private string _current = "";
    private int _failed;

    public TestProgressViewModel() => _timer.Tick += (_, _) => ShowProgress();

    [ObservableProperty] public partial int Total { get; private set; } = 1;
    [ObservableProperty] public partial int Done { get; private set; }

    /// <summary>実行中は「[3] 処理C (2/10件・1.5秒)」、終わったら結果のまとめ。</summary>
    [ObservableProperty] public partial string Text { get; private set; } = "";

    public void Start(int total)
    {
        (Total, Done, _failed, _current) = (total, 0, 0, "");
        _total.Restart();
        _timer.Start();
        ShowProgress();
    }

    /// <summary>別のジョブに替わったので、前の結果を消す。</summary>
    public void Clear() => (Done, Text) = (0, "");

    /// <summary>行の状態を進み具合に合わせる。</summary>
    public void Apply(StepViewModel row, TestProgress progress)
    {
        if (progress is TestStarted)
        {
            _step.Restart();
            _current = $"{row.Number} {row.Title} ";
        }
        else
        {
            Done++;
            if (progress is TestFailed) _failed++;
        }
        row.Status = progress switch
        {
            TestStarted => Running,
            TestSucceeded ok => $"✓ 成功 ({ok.ExitCode}) {Format(_step.Elapsed)}",
            TestFailed ng => $"✕ 失敗 ({ng.ExitCode}) {Format(_step.Elapsed)}",
        };
        ShowProgress();
    }

    /// <summary>実行が終わった。途中の行は中断とみなす。</summary>
    public void Finish(IEnumerable<StepViewModel> rows)
    {
        _timer.Stop();
        _total.Stop();
        foreach (var s in rows.Where(s => s.Status == Running)) s.Status = "中断";

        List<string> parts = [$"成功 {Done - _failed}"];
        if (_failed > 0) parts.Add($"失敗 {_failed}");
        if (Done < Total) parts.Add($"未完了 {Total - Done}");
        Text = $"実行終了: {string.Join("・", parts)} ({Format(_total.Elapsed)})";
    }

    private void ShowProgress() => Text = $"{_current}({Math.Min(Done + 1, Total)}/{Total}件・{Format(_total.Elapsed)})";

    private static string Format(TimeSpan time)
        => time.TotalSeconds < 10 ? $"{time.TotalSeconds:0.0}秒" : time.TotalMinutes < 1 ? $"{time.TotalSeconds:0}秒"
            : $"{(int)time.TotalMinutes}分{time.Seconds:00}秒";
}
