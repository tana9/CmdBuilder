namespace CmdBuilder.Domain.Importing;

/// <summary>
/// 手書きのcmdからジョブを組み立てる。よくある書き方だけを読み、分からない行は捨てずにコメントとして残す。
/// </summary>
public static class CmdParser
{
    /// <param name="file">cmdの場所。%~dp0 や相対パスの基準にする。</param>
    public static CmdImport Parse(string content, string file)
        => new StatementReader(new CmdScript(content), WinPath.Directory(file)).Read();
}
