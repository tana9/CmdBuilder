namespace CmdBuilder.Domain;

/// <summary>Gap は、変わっていない行を省いた印。</summary>
public enum DiffKind { Same, Removed, Added, Gap }

public sealed record DiffLine(DiffKind Kind, string Text);

/// <summary>2つの文章の違いを行ごとに調べる。</summary>
public static class TextDiff
{
    // これを超える組み合わせは、時間とメモリを使いすぎるので細かく比べない
    private const long Limit = 4_000_000;

    /// <summary>変わった行と、その前後の行。違いがなければ空。</summary>
    /// <param name="context">前後に残す、変わっていない行の数。</param>
    public static List<DiffLine> Changes(string before, string after, int context = 2)
        => Shorten(Compare(Lines(before), Lines(after)), context);

    private static string[] Lines(string text) => text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');

    private static List<DiffLine> Compare(string[] a, string[] b)
    {
        var head = 0;
        while (head < a.Length && head < b.Length && a[head] == b[head]) head++;
        var tail = 0;
        while (tail < a.Length - head && tail < b.Length - head && a[^(tail + 1)] == b[^(tail + 1)]) tail++;

        return [
            .. a[..head].Select(x => new DiffLine(DiffKind.Same, x)),
            .. CompareMiddle(a[head..^tail], b[head..^tail]),
            .. a[^tail..].Select(x => new DiffLine(DiffKind.Same, x))];
    }

    private static List<DiffLine> CompareMiddle(string[] a, string[] b)
    {
        if ((long)a.Length * b.Length > Limit)
            return [.. a.Select(x => new DiffLine(DiffKind.Removed, x)), .. b.Select(x => new DiffLine(DiffKind.Added, x))];

        var common = CommonLengths(a, b);
        List<DiffLine> result = [];
        int i = 0, j = 0;
        while (i < a.Length || j < b.Length)
        {
            if (i < a.Length && j < b.Length && a[i] == b[j]) { result.Add(new(DiffKind.Same, a[i++])); j++; }
            else if (j == b.Length || (i < a.Length && common[i + 1, j] >= common[i, j + 1])) result.Add(new(DiffKind.Removed, a[i++]));
            else result.Add(new(DiffKind.Added, b[j++]));
        }
        return result;
    }

    /// <summary>[i, j] は、a の i 行目以降と b の j 行目以降で、順番どおりに一致する行の最大数。</summary>
    private static int[,] CommonLengths(string[] a, string[] b)
    {
        var common = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
            for (var j = b.Length - 1; j >= 0; j--)
                common[i, j] = a[i] == b[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
        return common;
    }

    private static List<DiffLine> Shorten(List<DiffLine> lines, int context)
    {
        var keep = new bool[lines.Count];
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Kind == DiffKind.Same) continue;
            for (var n = Math.Max(0, i - context); n <= Math.Min(lines.Count - 1, i + context); n++) keep[n] = true;
        }

        List<DiffLine> result = [];
        for (var i = 0; i < lines.Count; i++)
        {
            if (keep[i]) result.Add(lines[i]);
            else if (result.Count > 0 && result[^1].Kind != DiffKind.Gap) result.Add(new(DiffKind.Gap, "..."));
        }
        if (result.Count > 0 && result[^1].Kind == DiffKind.Gap) result.RemoveAt(result.Count - 1);
        return result;
    }
}
