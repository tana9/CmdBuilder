using System.Text;

namespace CmdBuilder.Domain.Generation;

/// <summary>cmdの行を書きためる。</summary>
internal sealed class CmdWriter
{
    private const string Rule = "rem ------------------------------------------------------------";
    private const string BoldRule = "rem ============================================================";

    private readonly StringBuilder _sb = new();

    /// <summary>これまでに書いた行の数。</summary>
    public int LineCount { get; private set; }

    public void Line(string s = "")
    {
        _sb.Append(s).Append("\r\n");
        LineCount++;
    }

    /// <summary>前後を空行で区切らず、そのまま何行も書く。</summary>
    public void Lines(string block)
    {
        foreach (var line in block.ReplaceLineEndings("\n").Split('\n')) Line(line);
    }

    /// <summary>罫線で挟んだ見出し。</summary>
    public void Heading(bool bold, params IEnumerable<string> comments)
    {
        Line(bold ? BoldRule : Rule);
        foreach (var c in comments) Line($"rem {c}".TrimEnd());
        Line(bold ? BoldRule : Rule);
    }

    public override string ToString() => _sb.ToString();
}
