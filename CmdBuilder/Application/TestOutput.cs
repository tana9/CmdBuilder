using CmdBuilder.Domain.Generation;

namespace CmdBuilder.Application;

/// <summary>ステップの進み具合。種類はここにあるものだけで、switch で扱い漏れがあると警告になる。</summary>
/// <param name="Index">ジョブの中での位置。</param>
public closed record TestProgress(int Index);
public sealed record TestStarted(int Index) : TestProgress(Index);
public sealed record TestSucceeded(int Index, string ExitCode) : TestProgress(Index);
public sealed record TestFailed(int Index, string ExitCode) : TestProgress(Index);

/// <summary>テスト用cmdの出力1行を、ログに出す文字と進み具合に分けたもの。</summary>
public sealed record TestOutput(string? Log, TestProgress? Progress)
{
    public static TestOutput Parse(string line)
    {
        var at = line.IndexOf(CmdGenerator.Marker, StringComparison.Ordinal);
        if (at < 0) return new(line, null);
        var log = at > 0 ? line[..at] : null; // exeの出力が改行で終わらず、目印とつながった場合

        var p = line[(at + CmdGenerator.Marker.Length)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length < 2 || !int.TryParse(p[1], out var index)) return new(log, null);
        var code = p.ElementAtOrDefault(2) ?? "";
        return new(log, p[0] switch
        {
            "START" => new TestStarted(index),
            "OK" => new TestSucceeded(index, code),
            _ => new TestFailed(index, code),
        });
    }
}
