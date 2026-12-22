namespace CmdBuilder.Domain;

/// <summary>順番に実行するステップの並び。生成するcmd 1本分にあたる。名前は持たず、設定ファイルの名前で呼ぶ。</summary>
public sealed class Job
{
    public const string DefaultLogDir = "logs";

    /// <summary>ログの出力先。相対パスはcmdファイルの場所が基準。</summary>
    public string LogDir { get; set; } = DefaultLogDir;

    public List<Step> Steps { get; } = [];

    /// <summary>読み取ったときに、今は使えないため外した設定。保存しない。</summary>
    public List<string> Dropped { get; } = [];

    /// <summary>ステップと、cmdに表示する番号。コメント行は数えず、直前のexeの番号になる。</summary>
    public IEnumerable<(Step Step, int No)> NumberedSteps()
    {
        var no = 0;
        foreach (var s in Steps) yield return (s, s.IsExe ? ++no : no);
    }
}
