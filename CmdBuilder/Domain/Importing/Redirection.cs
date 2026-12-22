using System.Text.RegularExpressions;

namespace CmdBuilder.Domain.Importing;

/// <summary>「&gt; ファイル」などの入出力の指定を見分ける。</summary>
internal static partial class Redirection
{
    // 引用符の中を先に読み飛ばす
    [GeneratedRegex(@"""[^""]*""|\s*(?:(?<=\s)[012])?(?<op>>>?|<)\s*(?<to>&[012]|""[^""]*""|[^\s""<>&|]+)")]
    private static partial Regex Pattern();

    /// <summary>入出力の指定がないか、ログへの出力だけか。</summary>
    public static bool IsLogOnly(string text) => Pattern().Matches(text).All(m => !m.Groups["op"].Success || IsLog(m));

    /// <summary>ログへの出力は生成するcmdが自分で行うため外す。データの出力は引数に残す。</summary>
    public static string RemoveLogs(string args, List<string> notes) => Pattern().Replace(args, m =>
    {
        if (!m.Groups["op"].Success) return m.Value;
        if (!IsLog(m))
        {
            notes.Add($"入出力の指定「{m.Value.Trim()}」は引数に残しました。相対パスなら、基準のフォルダーを確認してください。");
            return m.Value;
        }
        if (!IsDiscarded(m)) notes.Add("ログファイルへの出力の指定は外しました。出力はこのツールのログに入ります。");
        return "";
    });

    private static bool IsDiscarded(Match m)
        => m.Groups["to"].Value is var to && (to.StartsWith('&') || to.Equals("nul", StringComparison.OrdinalIgnoreCase));

    private static bool IsLog(Match m) => m.Groups["op"].Value != "<"
        && (IsDiscarded(m) || m.Groups["to"].Value.Trim('"').EndsWith(".log", StringComparison.OrdinalIgnoreCase));
}
