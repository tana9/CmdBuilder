using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Presentation.Services;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>cmdを更新する前に見せる注意。</summary>
/// <param name="Careful">このPCから見つからないだけでなく、手を止めて見てほしいものがある。</param>
public sealed record UpdateWarnings(IReadOnlyList<string> Lines, bool Careful);

/// <summary>cmdを更新する前や画面から実行する前に、見つかった問題を知らせて続けてよいかを確かめる。</summary>
public sealed class IssueDialogs(JobInspector inspector, IDialogService dialogs)
{
    /// <returns>本番のcmdに関わる注意。エラーがあれば知らせて null。</returns>
    public async Task<UpdateWarnings?> CheckBeforeUpdateAsync(Job job)
    {
        var issues = await inspector.CheckAsync(job);
        if (StopOnErrors(issues)) return null;

        var warnings = issues.Where(i => i.Severity == Severity.Warning && !i.IsTestOnly).OrderBy(i => i.IsMissing).ToList();
        var lines = warnings.Select(i => i.Text).ToList();
        var empty = !job.Steps.Any(s => s.IsExe && s.Enabled);
        if (empty) lines.Insert(0, "有効なステップがありません");
        var off = job.Steps.Where(s => s.IsExe && !s.Enabled).Select(s => s.Title).ToList();
        if (lines.Count > 0 && off.Count > 0) lines.Add($"参考  無効のステップ {off.Count}件: {string.Join("、", off)}"); // これだけのためには尋ねない
        return new(lines, empty || warnings.Any(i => !i.IsMissing));
    }

    /// <summary>実際に動かすコマンドを見せて、実行してよいかを尋ねる。</summary>
    /// <param name="testArgs">テスト用の引数を使うなら true、本番の引数を使うなら false。</param>
    /// <returns>実行するステップにエラーがなく、了承を得られたら true。</returns>
    public async Task<bool> ConfirmRunAsync(Job job, IReadOnlyCollection<Step> steps, bool testArgs)
    {
        var issues = (await inspector.CheckAsync(job, steps))
            .Where(i => (i.Step == null || steps.Contains(i.Step)) && (testArgs || i.Field != StepField.TestArgs)).ToList();
        if (StopOnErrors(issues)) return false;

        var message = (testArgs
                ? "テスト引数で、次のコマンドをこのPCで実際に実行します。接続先がテスト環境であることを確認してください。"
                : "本番の引数で、次のコマンドをこのPCで実際に実行します。本番のデータが変わることがあります。")
            + "\n\n" + string.Join("\n", steps.Select(s => $"{s.Path} {(testArgs ? s.TestArgs : s.Args)}".TrimEnd()));
        List<string> notes =
        [
            .. steps.Where(s => !s.Enabled).Select(s => $"注意  {s.Title}: 無効にしている行です"),
            .. testArgs ? WithoutArgs(steps) : [],
            .. issues.Where(i => i.Severity == Severity.Warning).Select(i => i.Text),
        ];
        return dialogs.Ask(notes.Count == 0 ? message : $"{message}\n\n{Head(notes)}", testArgs ? "テスト引数で実行" : "本番の引数で実行");
    }

    // 引数で接続先を切り替えるexeは、引数がないと本番につながるかもしれない
    private static IEnumerable<string> WithoutArgs(IEnumerable<Step> steps)
        => steps.Where(s => s.TestArgs.Trim() == "")
            .Select(s => $"注意  {s.Title}: テスト引数が空なので、引数なしで動きます{(s.Args.Trim() == "" ? "(本番と同じ)" : "")}");

    private static string Head(List<string> notes)
        => string.Join("\n", notes.Take(20)) + (notes.Count > 20 ? $"\nほか{notes.Count - 20}件" : "");

    private bool StopOnErrors(IEnumerable<Issue> issues)
    {
        var errors = issues.Where(i => i.Severity == Severity.Error).Select(i => i.Text).ToList();
        if (errors.Count > 0) dialogs.ShowError("先に次のエラーを直してください。\n\n" + string.Join("\n", errors));
        return errors.Count > 0;
    }
}
