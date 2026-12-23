using static CmdBuilder.Domain.Generation.CmdText;

namespace CmdBuilder.Domain.Generation;

/// <summary>ステップ1つ分の行を書く。</summary>
/// <param name="onScreen">画面から動かすなら true。どのステップかを画面に伝える番号を添え、出力はログに回さない。</param>
internal sealed class StepWriter(CmdWriter w, bool onScreen)
{
    /// <param name="no">cmdに表示する番号。</param>
    /// <param name="index">ジョブの中での位置。</param>
    public void WriteExe(Step s, int no, int index, string args)
    {
        w.Line();
        w.Heading(bold: false, [$"[{no}] {Comment(s.Title)}", .. Notes(s)]);
        if (onScreen) w.Line($"set \"CB_INDEX={index}\"");
        w.Line($"set \"CB_NAME=[{no}] {Quoted(s.Title)}\"");
        w.Line($"set \"CB_EXE={(s.IsCommand ? "" : Location(s.Path))}\"");
        w.Line($"set \"CB_FOLDER={Folder(s)}\"");
        // リダイレクトを先頭に置くと、引数末尾の数字が「1>>」のように解釈されない
        w.Line($"call :開始 && {(onScreen ? "" : ">>\"%CB_LOG%\" 2>&1 ")}{Command(s)}{(args == "" ? "" : " " + args)}{(ShellCommand.HidesFailure(s.Path) ? " || rem 失敗を終了コードに反映させる" : "")}");
        if (ShellCommand.IsRobocopy(s.Path))
        {
            w.Line("rem robocopyは、7以下なら成功");
            w.Line("if errorlevel 1 if not errorlevel 8 cmd /c exit 0");
        }
        w.Line($"call :終了 || {(s.OnError == OnError.Stop ? "goto :中断" : "call :失敗しても続行")}");
    }

    public void WriteDisabled(Step s, int no)
    {
        w.Line();
        w.Line($"rem [{no}] {Comment(s.Title)} (無効。実行しない)");
        foreach (var line in Notes(s)) w.Line($"rem {line}");
    }

    public void WriteComment(Step s)
    {
        w.Line();
        w.Heading(bold: true, [$"■ {Comment(s.Title)}", .. Notes(s)]);
    }

    // 前に文字を置く。「rem /?」だと、remの使い方が表示されてしまう
    private static IEnumerable<string> Notes(Step s)
        => s.Notes.Select((line, n) => (n == 0 ? "説明: " : "    - ") + Comment(line));

    // callを付けないと、呼び出し先が終わった時点でこのcmdも終わる。
    // callは変数を2回展開するので、%% と書いて2回目だけで展開させ、パスの中の % や ^ が変わらないようにする
    private static string Command(Step s)
    {
        // 確認を求められても待ち続けないよう、入力を閉じておく
        if (s.IsCommand) return (ShellCommand.AllowsNoInput(s.Path) ? "<nul " : "") + OneLine(s.Path);
        return WinPath.IsBatch(OneLine(s.Path)) ? "call \"%%CB_EXE%%\"" : "\"%CB_EXE%\"";
    }
}
