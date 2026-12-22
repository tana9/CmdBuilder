using System.Text.RegularExpressions;

namespace CmdBuilder.Domain.Generation;

/// <summary>引数の {yyyyMMdd} や {yyyyMMdd:-1}(1日前)を、cmdの実行時の日付が入る変数に置き換える。</summary>
internal sealed partial class DateTokens
{
    private readonly List<DateVariable> _variables = [];

    [GeneratedRegex(@"\{(yyyy[yMdHms/_\-]*)(?::([+-]?\d{1,5}))?\}")]
    private static partial Regex Token();

    public bool Any => _variables.Count > 0;

    public string Replace(string args) => Token().Replace(args, m =>
    {
        var variable = new DateVariable(m.Groups[1].Value, m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0);
        if (!_variables.Contains(variable)) _variables.Add(variable);
        return $"%{variable.Name}%";
    });

    /// <summary>これまでに置き換えた変数を用意する行を書く。</summary>
    public void WriteTo(CmdWriter w)
    {
        foreach (var v in _variables)
        {
            w.Line();
            w.Line($"rem 引数に使う日付: {v.Day}");
            w.Line($"call :日付 {v.Name} {v.Format} {v.Days} || goto :中断");
        }
    }

    private sealed record DateVariable(string Format, int Days)
    {
        public string Day => Days switch
        {
            0 => "実行日",
            < 0 => $"{-Days}日前",
            _ => $"{Days}日後",
        };

        /// <summary>使っている所だけを見ても、いつの日付か分かる名前。</summary>
        public string Name => $"CB_{Day}_{Format}";
    }
}
