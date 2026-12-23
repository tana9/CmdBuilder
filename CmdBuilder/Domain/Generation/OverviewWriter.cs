using static CmdBuilder.Domain.Generation.CmdText;

namespace CmdBuilder.Domain.Generation;

/// <summary>cmdの先頭に、何をどの順に実行するかの一覧を書く。</summary>
internal static class OverviewWriter
{
    private const string StopNote = "失敗したら中断";

    /// <param name="targets">実行するステップ。</param>
    /// <param name="onScreen">画面から動かすなら true。実行しないものは一覧にも出さない。</param>
    public static void Write(CmdWriter w, Job job, IReadOnlyCollection<Step> targets, bool onScreen)
    {
        List<string> lines = [];
        if (onScreen) lines.Add(" (画面からの実行)");
        lines.Add($" {CmdGenerator.Notice}直接編集しないでください。");
        lines.Add(" 変更するときは、同じ名前の .toml を CmdBuilder で開きます。");
        lines.Add("");
        lines.Add(" 処理の流れ (上から順に実行し、失敗しても次へ進みます。失敗があれば、最後に失敗の終了コードを返します)");
        if (targets.Any(s => s.OnError == OnError.Stop)) lines.Add($" 「{StopNote}」の処理が失敗したときは、残りを実行せずに終わります。");
        foreach (var (step, no) in job.NumberedSteps())
        {
            if (!step.IsExe && !onScreen) lines.Add($"  ■ {Comment(step.Title)}{Note(step)}");
            else if (step.IsExe && (!onScreen || targets.Contains(step))) lines.Add(Describe(step, no, targets.Contains(step)));
        }
        if (UsesCmdFolder(job, targets, onScreen))
        {
            lines.Add("");
            lines.Add($" {CmdGenerator.CmdFolder} は、このcmdのあるフォルダーを表します。");
        }
        w.Heading(bold: true, lines);
    }

    private static bool UsesCmdFolder(Job job, IReadOnlyCollection<Step> targets, bool onScreen)
        => (!onScreen && !WinPath.IsRooted(OneLine(job.LogDir)))
            || targets.Any(s => (!s.IsCommand && !WinPath.IsRooted(OneLine(s.Path))) || Folder(s).StartsWith(CmdGenerator.CmdFolder, StringComparison.Ordinal));

    private static string Describe(Step s, int no, bool runs)
    {
        var state = !runs ? " (無効。実行しない)"
            : s.OnError == OnError.Stop ? $" ({StopNote})"
            : "";
        return $"   [{no}] {Comment(s.Title)}{state}{Note(s)}";
    }

    // 一目で追えるよう、補足は最初の行だけにする
    private static string Note(Step s) => s.Notes.FirstOrDefault() is { } first ? $" … {Comment(first)}" : "";
}
