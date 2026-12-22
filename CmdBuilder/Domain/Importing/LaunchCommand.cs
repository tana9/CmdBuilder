using System.Text.RegularExpressions;

namespace CmdBuilder.Domain.Importing;

/// <summary>start / cmd /c / call を外した、実際に動かす命令。</summary>
/// <param name="Directory">動かすフォルダー。分からなければ null。</param>
/// <param name="Moved">フォルダーが明示的に指定されているか。</param>
internal sealed partial record LaunchCommand(string Text, string? Directory, bool Moved)
{
    [GeneratedRegex(@"^start\s+(?:""[^""]*""\s*)?(?<opts>(?:/(?:d\s*(?:""[^""]*""|\S+)|\w+)\s+)*)(?<rest>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex Start();

    [GeneratedRegex(@"/d\s*(?:""([^""]*)""|(\S+))", RegexOptions.IgnoreCase)]
    private static partial Regex StartDirectory();

    [GeneratedRegex(@"/w(ait)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex StartWait();

    [GeneratedRegex(@"^cmd(?:\.exe)?\s+/c\s+(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex CmdC();

    /// <returns>読み取れなければ null。</returns>
    public static LaunchCommand? Parse(string text, WorkingDirectory current, List<string> notes)
    {
        var command = new LaunchCommand(text.Trim(), current.Path, current.Moved);
        if (CmdSyntax.IsWord(command.Text, "start"))
        {
            if (command.WithoutStart(notes) is not { } inner) return null;
            command = inner;
        }
        return command with { Text = WithoutCall(WithoutCmd(command.Text)) };
    }

    private LaunchCommand? WithoutStart(List<string> notes)
    {
        if (Start().Match(Text) is not { Success: true } m) return null;
        var command = this with { Text = m.Groups["rest"].Value.Trim() };
        var options = m.Groups["opts"].Value;
        if (StartDirectory().Match(options) is { Success: true } d)
        {
            var dir = d.Groups[1].Value + d.Groups[2].Value;
            if (CmdVariables.HasReference(dir) || Directory == null) return null;
            command = command with { Directory = WinPath.Combine(Directory, CmdVariables.Unescape(dir)), Moved = true };
            options = options.Remove(d.Index, d.Length);
        }
        if (!StartWait().IsMatch(options)) notes.Add("終了を待たない start で動かしていた実行ファイルも、1つずつ順番に実行します。");
        return command;
    }

    private static string WithoutCmd(string text)
    {
        if (CmdC().Match(text) is not { Success: true } m) return text;
        text = m.Groups[1].Value.Trim();
        return text.StartsWith("\"\"") && text.EndsWith('"') ? text[1..^1] : text;
    }

    private static string WithoutCall(string text) => CmdSyntax.IsWord(text, "call") ? text[4..].Trim() : text;
}
