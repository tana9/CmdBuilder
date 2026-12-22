using System.Text.RegularExpressions;

namespace CmdBuilder.Domain.Importing;

/// <summary>set で決めた変数を覚え、文の中の変数を値に置き換える。</summary>
internal sealed partial class CmdVariables(string scriptDirectory)
{
    private readonly Dictionary<string, string> _values = [with(StringComparer.OrdinalIgnoreCase)];
    private readonly HashSet<string> _unknown = [with(StringComparer.OrdinalIgnoreCase)];

    // 引数(%1)と %% は変数名の始まりと間違えないよう先に見る
    [GeneratedRegex(@"%%|%~dp0|%[0-9*]|%(?<n>[^%:=\s""&|<>]+)(?<m>:[^%\r\n]*)?%|!(?<n>[^!:=\s""&|<>]+)(?<m>:[^!\r\n]*)?!", RegexOptions.IgnoreCase)]
    private static partial Regex Reference();

    [GeneratedRegex(@"^set\s+(?:""(?<n>[^=""/]+)=(?<v>.*)""|(?<n>[^=""/]+)=(?<v>.*))\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Assignment();

    [GeneratedRegex(@"\bset\s+(?:/[ap]\s+)?""?(?<n>[^=""\s/]+)\s*=", RegexOptions.IgnoreCase)]
    private static partial Regex AnyAssignment();

    [GeneratedRegex("![^!]+!")]
    private static partial Regex DelayedReference();

    /// <returns>読み取れない set なら false。</returns>
    public bool TrySet(string text)
    {
        if (Assignment().Match(text) is not { Success: true } m) return !text.Contains('=');
        _values[NameIn(m)] = m.Groups["v"].Value;
        return true;
    }

    /// <summary>読み取れなかった文で決めている変数は、値が分からないものとする。</summary>
    public void Forget(string statement)
    {
        foreach (Match m in AnyAssignment().Matches(statement))
        {
            _values.Remove(NameIn(m));
            _unknown.Add(NameIn(m));
        }
    }

    public string Expand(string text, string? currentDirectory) => Reference().Replace(text, m =>
    {
        if (m.Value.Equals("%~dp0", StringComparison.OrdinalIgnoreCase)) return Escape(scriptDirectory.TrimEnd('\\') + "\\");
        if (!m.Groups["n"].Success || m.Groups["m"].Success) return m.Value;
        var name = m.Groups["n"].Value;
        if (_values.TryGetValue(name, out var value)) return value;
        return name.Equals("cd", StringComparison.OrdinalIgnoreCase) && currentDirectory != null ? Escape(currentDirectory) : m.Value;
    });

    /// <summary>文の中にある、値の分からない変数。</summary>
    public IEnumerable<string> UnknownIn(string text)
        => Reference().Matches(text).Where(m => _unknown.Contains(m.Groups["n"].Value)).Select(m => m.Value);

    /// <summary>cmdの中で使われていない変数。exeに渡す環境変数かもしれない。</summary>
    public IEnumerable<string> Unused(IEnumerable<string> lines)
        => _values.Keys.Where(name => !lines.Any(l => !Assigns(l, name) && Uses(l, name)));

    private static bool Assigns(string line, string name)
        => Assignment().Match(line) is { Success: true } m && NameIn(m).Equals(name, StringComparison.OrdinalIgnoreCase);

    private static bool Uses(string line, string name)
        => Reference().Matches(line).Any(m => m.Groups["n"].Value.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static string NameIn(Match m) => m.Groups["n"].Value.Trim();

    private static string Escape(string s) => s.Replace("%", "%%");
    public static string Unescape(string s) => s.Replace("%%", "%");
    public static bool HasReference(string s) => s.Replace("%%", "").Contains('%') || DelayedReference().IsMatch(s);
}
