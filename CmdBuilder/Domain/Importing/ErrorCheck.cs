using System.Text.RegularExpressions;

namespace CmdBuilder.Domain.Importing;

/// <summary>「if errorlevel 1 …」のような、直前の結果を調べる文。</summary>
/// <param name="SuccessCodes">成功とみなす終了コード。</param>
/// <param name="OnFailure">失敗したときの命令。無ければ null。</param>
/// <param name="OnSuccess">成功したときの命令。無ければ null。</param>
internal sealed partial record ErrorCheck(string SuccessCodes, string? OnFailure, string? OnSuccess)
{
    [GeneratedRegex(@"^if\s+(?:/i\s+)?(?<not>not\s+)?(?:errorlevel\s+(?<level>\d+)|""?[%!]errorlevel[%!]""?\s*(?<op>==|equ|neq|gtr|geq|lss|leq)\s*""?(?<value>\d+)""?)\s*(?<rest>.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Pattern();

    /// <returns>結果を調べる文でないか、終了コードの一覧で表せない条件なら null。</returns>
    public static ErrorCheck? Parse(string text)
    {
        if (Pattern().Match(text) is not { Success: true } m || ReadCondition(m) is not { } c) return null;
        var (then, other) = CmdSyntax.Branches(m.Groups["rest"].Value);
        return c.ThenIsSuccess ? new(c.Codes, other, then) : new(c.Codes, then, other);
    }

    private static (string Codes, bool ThenIsSuccess)? ReadCondition(Match m)
    {
        var level = m.Groups["level"];
        var op = level.Success ? "geq" : m.Groups["op"].Value.ToLowerInvariant();
        if (!int.TryParse(level.Success ? level.Value : m.Groups["value"].Value, out var n)) return null;
        var not = m.Groups["not"].Success;
        return op switch
        {
            "geq" => Below(n, not),
            "gtr" => Below(n + 1, not),
            "lss" => Below(n, !not),
            "leq" => Below(n + 1, !not),
            "neq" => (n.ToString(), not),
            _ => (n.ToString(), !not), // == と equ
        };
    }

    private static (string, bool)? Below(int limit, bool thenIsSuccess)
        => limit is >= 1 and <= 32 ? (string.Join(",", Enumerable.Range(0, limit)), thenIsSuccess) : null;
}
