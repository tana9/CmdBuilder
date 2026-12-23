namespace CmdBuilder.Domain.Generation;

/// <summary>cmdの中に文字を安全に埋め込むための変換。</summary>
internal static class CmdText
{
    public static string OneLine(string s) => s.ReplaceLineEndings(" ").Trim();
    public static string Percent(string s) => s.Replace("%", "%%");
    public static string Comment(string s) => Percent(OneLine(s)).TrimEnd('^');
    /// <summary>場所を表す文字。相対パスは、cmdのある場所 (%~dp0) を基準にする。</summary>
    public static string Location(string path) => (WinPath.IsRooted(OneLine(path)) ? "" : CmdGenerator.CmdFolder) + Percent(OneLine(path));

    /// <summary>
    /// 動かすフォルダー。net は使わないので、必ずあるWindowsのフォルダーにする。
    /// 共有フォルダーに移ると空いているドライブ文字が使われ、net use で割り当てたい文字とぶつかることがある。
    /// </summary>
    public static string Folder(Step s)
        => ShellCommand.IsNet(s.Path) && s.WorkDir.Trim() == "" ? "%SystemRoot%" : Location(s.EffectiveWorkDir);

    public static string Quoted(string s) => Percent(OneLine(s)).Replace('"', '\'');
}
