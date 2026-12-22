using System.Text.RegularExpressions;

namespace CmdBuilder.Domain.Importing;

/// <summary>cmdの行を先頭から順に渡す。ラベルへの移動と終わりも覚える。</summary>
internal sealed partial class CmdScript
{
    private readonly List<(int No, string Text)> _lines = [];
    private int _next, _skipTo;
    private bool _ended;

    public CmdScript(string content)
    {
        var raw = content.ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < raw.Length; i++)
        {
            var no = i + 1;
            var text = raw[i].Trim().TrimStart('@').TrimStart();
            while (text.EndsWith('^') && i + 1 < raw.Length && !CmdSyntax.IsComment(text))
                text = text[..^1] + raw[++i].Trim();
            _lines.Add((no, text));
        }
    }

    [GeneratedRegex(@"\.(exe|cmd|bat)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ProgramName();

    public IEnumerable<string> Lines => _lines.Select(l => l.Text);

    /// <summary>直前に渡した文の行番号。</summary>
    public int LineNo { get; private set; }

    /// <summary>次の文。goto で飛ばされるところや、終わったあとの文は Skipped になる。</summary>
    public (string Text, bool Skipped)? Next()
    {
        if (_next >= _lines.Count) return null;
        var skipped = _ended || _next < _skipTo;
        return (NextStatement(), skipped);
    }

    public void End() => _ended = true;

    /// <summary>先にあるラベルへ進む。戻る向きやラベルが無いときは進まず false。</summary>
    public bool TryGoTo(string label)
    {
        if (CmdSyntax.IsEndOfFile(label)) { End(); return true; }
        var target = FindLabel(label);
        if (target < _next) return false;
        _skipTo = target;
        return true;
    }

    /// <summary>ラベルから終わりまでにexeの実行がないか。なければ、そこへ飛ぶのは中断と同じ。</summary>
    public bool OnlyEndsAt(string label)
    {
        if (CmdSyntax.IsEndOfFile(label)) return true;
        var start = FindLabel(label);
        if (start < 0) return false;
        foreach (var text in Lines.Skip(start + 1))
        {
            if (CmdSyntax.IsWord(text, "exit")) return true;
            if (CmdSyntax.IsWord(text, "goto")) return CmdSyntax.IsEndOfFile(CmdSyntax.LabelName(text));
            if (CmdSyntax.IsComment(text) || CmdSyntax.IsQuiet(text)) continue;
            if (CmdSyntax.IsWord(text, "call") || ProgramName().IsMatch(text)) return false;
        }
        return true;
    }

    // かっこが閉じるまでを1つの文にする
    private string NextStatement()
    {
        (LineNo, var text) = _lines[_next++];
        if (!MayOpenBlock(text)) return text;

        var block = text;
        var depth = CmdSyntax.Depth(text);
        for (var i = _next; depth > 0 && i < _lines.Count; i++)
        {
            block += "\n" + _lines[i].Text;
            depth += CmdSyntax.Depth(_lines[i].Text);
            if (depth > 0) continue;
            _next = i + 1;
            return block;
        }
        return text;
    }

    private static bool MayOpenBlock(string text) => !CmdSyntax.IsLabel(text) && !CmdSyntax.IsComment(text)
        && (CmdSyntax.IsWord(text, "if") || CmdSyntax.IsWord(text, "for") || text.StartsWith('(') || text.EndsWith('('));

    private int FindLabel(string label) => _lines.FindIndex(l => CmdSyntax.IsLabel(l.Text)
        && CmdSyntax.LabelName(l.Text).Equals(label, StringComparison.OrdinalIgnoreCase));
}
