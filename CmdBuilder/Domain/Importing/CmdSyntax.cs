using System.Text.RegularExpressions;

namespace CmdBuilder.Domain.Importing;

/// <summary>cmdの文を、引用符・エスケープ・かっこに気を付けて分解する。</summary>
internal static partial class CmdSyntax
{
    private static readonly HashSet<string> Quiet =
        [with(StringComparer.OrdinalIgnoreCase), "setlocal", "endlocal", "chcp", "pause", "title", "cls", "color", "echo"];

    [GeneratedRegex(@"^(?:rem(?=\s|$)|::)\s*(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex RemLine();

    public static bool IsComment(string text) => RemLine().IsMatch(text);

    /// <summary>コメントの本文。コメントでなければ null。</summary>
    public static string? CommentBody(string text) => RemLine().Match(text) is { Success: true } m ? m.Groups[1].Value : null;

    public static bool IsLabel(string text) => text.StartsWith(':') && !text.StartsWith("::");

    /// <summary>「:名前」か「goto 名前」の名前。</summary>
    public static string LabelName(string text)
        => (IsLabel(text) ? text[1..] : text[4..].Trim().TrimStart(':')).Trim().Split(' ', '\t')[0];

    public static bool IsEndOfFile(string label) => label.Equals("eof", StringComparison.OrdinalIgnoreCase);

    public static bool IsWord(string text, string word) => text.StartsWith(word, StringComparison.OrdinalIgnoreCase)
        && (text.Length == word.Length || " \t.\\/:(\"".Contains(text[word.Length]));

    /// <summary>表示や設定だけで、読み飛ばしてよいもの。</summary>
    public static bool IsQuiet(string text)
        => Quiet.Any(q => IsWord(text, q)) && Split(text).Count == 1 && Redirection.IsLogOnly(text);

    /// <summary>「(…) else (…)」か、かっこのない1つの命令を分ける。</summary>
    public static (string Then, string? Else) Branches(string text)
    {
        if (!text.StartsWith('(')) return (text, null);
        var depth = 0;
        foreach (var (i, c) in Plain(text))
        {
            if (c == '(') depth++;
            if (c != ')' || --depth > 0) continue;
            var tail = text[(i + 1)..].Trim();
            return (text[1..i], IsWord(tail, "else") ? tail[4..].Trim() : null);
        }
        return (text[1..], null);
    }

    /// <summary>かっこの中などに並ぶ命令。コメントは除く。</summary>
    public static List<string> Commands(string body)
    {
        body = body.Trim();
        if (body.StartsWith('(')) body = Branches(body).Then;
        return [.. body.Split('\n').SelectMany(l => Split(l.Trim())).Select(p => p.Text).Where(t => t != "" && !IsComment(t))];
    }

    /// <summary>&amp; や || で区切る。Op はその命令の前にある記号。</summary>
    public static List<(string Op, string Text)> Split(string text)
    {
        List<(string, string)> parts = [];
        var (start, depth, op) = (0, 0, "");
        foreach (var (i, c) in Plain(text))
        {
            if (c == '(') depth++;
            if (c == ')') depth--;
            if (depth > 0 || i < start || !IsSeparator(text, i)) continue;
            parts.Add((op, Trim(text[start..i])));
            op = i + 1 < text.Length && text[i + 1] == c ? $"{c}{c}" : $"{c}";
            start = i + op.Length;
        }
        parts.Add((op, Trim(text[start..])));
        return parts;

        static string Trim(string s) => s.Trim().TrimStart('@');
    }

    /// <summary>開いたままのかっこの数。</summary>
    public static int Depth(string text)
        => IsComment(text) ? 0 : Plain(text).Sum(p => p.Char == '(' ? 1 : p.Char == ')' ? -1 : 0);

    // 「2>&1」の & は区切りではない
    private static bool IsSeparator(string text, int i)
        => text[i] == '|' || (text[i] == '&' && !(i > 0 && text[i - 1] is '>' or '<'));

    // 引用符の中と ^ の次の文字を除く
    private static IEnumerable<(int Index, char Char)> Plain(string text)
    {
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '"') quoted = !quoted;
            else if (text[i] == '\n') quoted = false;
            else if (quoted) continue;
            else if (text[i] == '^') i++;
            else yield return (i, text[i]);
        }
    }
}
