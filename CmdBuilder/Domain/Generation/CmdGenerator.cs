using static CmdBuilder.Domain.Generation.CmdText;

namespace CmdBuilder.Domain.Generation;

/// <summary>ジョブ定義からcmdファイルの中身を作る。上から、処理の一覧、ステップ、共通の処理の順に書く。</summary>
public static class CmdGenerator
{
    /// <summary>画面から動かしたときの進み具合を画面に伝えるための目印。</summary>
    public const string Marker = "##CMDBUILDER##";

    /// <summary>cmdの中で、そのcmdのあるフォルダーを表す変数。</summary>
    internal const string CmdFolder = "%~dp0";

    /// <summary>生成したcmdを見分ける文。変えると、以前に生成したcmdが手書きとみなされる。</summary>
    internal const string Notice = "CmdBuilderで生成したファイルです。";

    // cmd.exeは少しずつ読みながら動くので、途中で中身が変わると、ずれた位置から続きを実行してしまう。
    // 開いたままにしておけば、置き換えられない
    private const string HoldFile = """
        rem 実行中に書き換えられないよう、このファイルを開いたままにして動かす
        9<"%~f0" call :本体 %*
        exit /b %ERRORLEVEL%

        :本体
        """;

    private const string Finished = """
        set "CB_MSG=正常終了"
        if defined CB_FAILED set "CB_MSG=異常終了: 最後まで実行しましたが、失敗したステップがあります"
        call :ログ
        rem 失敗したステップがあれば、最初に失敗した実行ファイルの終了コードを返す
        if defined CB_FAILED exit /b %CB_FAILED%
        exit /b 0
        """;

    private const string Stopped = """
        :中断
        rem 失敗した実行ファイルの終了コードを返す
        set "CB_MSG=異常終了: %CB_NAME% で中断しました"
        call :ログ
        exit /b %CB_RC%
        """;

    /// <summary>このツールで生成したcmdか。</summary>
    public static bool IsGenerated(string content) => content.Contains($"rem  {Notice}");

    /// <summary>本番用のcmd。</summary>
    public static string Generate(Job job) => GenerateWithLines(job).Text;

    /// <summary>本番用のcmdと、各ステップの行の範囲。</summary>
    public static GeneratedCmd GenerateWithLines(Job job)
        => Build(job, [.. job.Steps.Where(s => s.IsExe && s.Enabled)], s => s.Args, onScreen: false);

    /// <summary>画面からすぐに動かすcmd。指定したステップだけを動かし、結果は標準出力に出す。</summary>
    /// <param name="testArgs">テスト用の引数を使うなら true、本番の引数を使うなら false。</param>
    public static string GenerateRun(Job job, IReadOnlyCollection<Step> steps, bool testArgs)
        => Build(job, [.. job.Steps.Where(s => s.IsExe && steps.Contains(s))], s => testArgs ? s.TestArgs : s.Args, onScreen: true).Text;

    private static GeneratedCmd Build(Job job, List<Step> targets, Func<Step, string> argsOf, bool onScreen)
    {
        var dates = new DateTokens();
        var args = targets.ToDictionary(s => s, s => dates.Replace(OneLine(argsOf(s))));

        var w = new CmdWriter();
        w.Line("@echo off");
        w.Line("chcp 932 >nul"); // 日本語のコメントやラベルより先に切り替える
        w.Line("setlocal EnableExtensions DisableDelayedExpansion");
        OverviewWriter.Write(w, job, targets, onScreen);
        w.Line();
        if (!onScreen)
        {
            w.Lines(HoldFile);
            WriteLogFolder(w, job);
        }
        w.Line("call :準備 || exit /b 1");
        dates.WriteTo(w);
        var lines = WriteSteps(w, job, args, onScreen);
        w.Line();
        w.Heading(bold: false, "すべて実行した");
        w.Lines(Finished);
        w.Lines(Stopped);
        new SharedRoutines(w, onScreen).Write(dates.Any);
        return new(w.ToString(), lines);
    }

    private static void WriteLogFolder(CmdWriter w, Job job)
    {
        var dir = OneLine(job.LogDir).TrimEnd('\\', '/');
        w.Line("rem ログを出すフォルダー");
        w.Line($"set \"CB_LOG_FOLDER={Location(dir == "" ? "." : dir)}\"");
    }

    private static List<LineRange> WriteSteps(CmdWriter w, Job job, Dictionary<Step, string> args, bool onScreen)
    {
        var writer = new StepWriter(w, onScreen);
        List<LineRange> lines = [];
        foreach (var (index, (step, no)) in job.NumberedSteps().Index())
        {
            var before = w.LineCount;
            if (args.TryGetValue(step, out var a)) writer.WriteExe(step, no, index, a);
            else if (!onScreen && step.IsExe) writer.WriteDisabled(step, no);
            else if (!onScreen) writer.WriteComment(step);
            // 区切りの空行は、ステップの部分に含めない
            lines.Add(new(before + 2, Math.Max(0, w.LineCount - before - 1)));
        }
        return lines;
    }
}
