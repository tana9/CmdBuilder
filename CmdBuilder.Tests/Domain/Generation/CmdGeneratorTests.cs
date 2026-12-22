using System.Text.RegularExpressions;

using CmdBuilder.Domain;
using CmdBuilder.Domain.Generation;

using Xunit;

using static CmdBuilder.Tests.Samples;

namespace CmdBuilder.Tests.Domain.Generation;

public partial class CmdGeneratorTests
{
    [GeneratedRegex(@"(?:goto|call) (:\w+)")]
    private static partial Regex Jump();

    [Fact]
    public void 先頭の一覧で処理の流れが分かる()
    {
        var (a, b, off) = (Exe("処理A"), Exe("処理B"), Exe("処理C"));
        (b.OnError, off.Enabled) = (OnError.Continue, false);
        a.Name += "\n補足1\n\n補足2 100%";
        off.Name += "\r\n今は使わない";
        var cmd = CmdGenerator.Generate(JobOf(new Step { Name = "全体" }, a, b, off));
        Assert.Contains("""
            rem   ■ 全体
            rem    [1] 処理A (失敗したら中断) … 補足1
            rem    [2] 処理B
            rem    [3] 処理C (無効。実行しない) … 今は使わない

            """.ReplaceLineEndings("\r\n"), cmd);
        Assert.Contains("rem [1] 処理A\r\nrem 説明: 補足1\r\nrem     - 補足2 100%%\r\n", cmd);
        Assert.Contains("rem [3] 処理C (無効。実行しない)\r\nrem 説明: 今は使わない\r\n", cmd);
        Assert.DoesNotContain("処理C.exe", cmd);
        Assert.True(CmdGenerator.IsGenerated(cmd));
        Assert.Contains("「失敗したら中断」の処理が失敗したときは", cmd);
        Assert.DoesNotContain("失敗したら中断", CmdGenerator.Generate(JobOf(b))); // 中断する行がなければ触れない
    }

    [Fact]
    public void 各ステップがcmdのどの行かが分かる()
    {
        var (a, off) = (Exe("処理A"), Exe("処理C"));
        (off.Enabled, off.Name) = (false, "処理C\n今は使わない");
        a.Args = "{yyyyMMdd}"; // 前に日付の行が入っても、ずれない
        var cmd = CmdGenerator.GenerateWithLines(JobOf(new Step { Name = "全体" }, a, off));
        var all = cmd.Text.Split("\r\n");
        var parts = cmd.StepLines.Select(r => all[(r.First - 1)..(r.First - 1 + r.Count)]).ToList();
        Assert.Equal(3, parts.Count);
        Assert.Equal("rem ■ 全体", parts[0][1]);
        Assert.Equal(3, parts[0].Length);
        Assert.Equal("rem [1] 処理A", parts[1][1]);
        Assert.StartsWith("call :終了", parts[1][^1]);
        Assert.Equal(["rem [2] 処理C (無効。実行しない)", "rem 説明: 今は使わない"], parts[2]);
    }

    [Fact]
    public void 以前の形で生成したcmdも見分ける()
        => Assert.True(CmdGenerator.IsGenerated("@echo off\r\nrem  CmdBuilderで生成したファイルです。直接編集しないでください。\r\n"));

    [Fact]
    public void 並び順どおりに出力しバッチにはcallを付ける()
    {
        var bat = Exe("b");
        bat.Path = @"D:\batch\b.cmd";
        var cmd = CmdGenerator.Generate(JobOf(bat, Exe("a")));
        var first = cmd.IndexOf("set \"CB_EXE=D:\\batch\\b.cmd\"\r\nset \"CB_FOLDER=D:\\batch\"\r\ncall :開始 && >>\"%CB_LOG%\" 2>&1 call \"%%CB_EXE%%\" /p\r\n");
        var second = cmd.IndexOf("set \"CB_EXE=D:\\batch\\a.exe\"\r\nset \"CB_FOLDER=D:\\batch\"\r\ncall :開始 && >>\"%CB_LOG%\" 2>&1 \"%CB_EXE%\" /p\r\n");
        Assert.True(first > 0 && first < second);
    }

    [Theory]
    [InlineData(@"bin\a.exe", @"%~dp0bin\a.exe", @"%~dp0bin")]
    [InlineData(@"..\bin\a.exe", @"%~dp0..\bin\a.exe", @"%~dp0..\bin")]
    [InlineData("a.exe", "%~dp0a.exe", "%~dp0")]
    public void 相対パスはcmdのある場所を基準にする(string path, string exe, string folder)
    {
        var s = Exe("a");
        s.Path = path;
        var job = JobOf(s);
        job.LogDir = @"D:\logs";
        var cmd = CmdGenerator.Generate(job);
        Assert.Contains($"set \"CB_EXE={exe}\"\r\nset \"CB_FOLDER={folder}\"\r\n", cmd);
        Assert.Contains("%~dp0 は、このcmdのあるフォルダーを表します。", cmd);
        s.Path = @"D:\a.exe";
        Assert.DoesNotContain("%~dp0", CmdGenerator.Generate(job));
    }
    [Fact]
    public void テスト用cmdに本番の引数と対象外のステップは入らない()
    {
        var a = Exe("a", "/env:test");
        a.Args = "/env:prod";
        var cmd = CmdGenerator.GenerateRun(JobOf(a, Exe("b")), [a], testArgs: true);
        Assert.Contains("\"%CB_EXE%\" /env:test\r\n", cmd);
        Assert.DoesNotContain("/env:prod", cmd);
        Assert.DoesNotContain("b.exe", cmd);
    }

    [Fact]
    public void テスト引数が空なら引数なしで動かす()
    {
        var s = Exe("a", "");
        Assert.Contains("\"%CB_EXE%\"\r\n", CmdGenerator.GenerateRun(JobOf(s), [s], testArgs: true));
    }

    [Fact]
    public void 日付の指定は変数に置き換わり同じ指定はまとめる()
    {
        var s = Exe("a");
        s.Args = "/d:{yyyyMMdd} /f:{yyyyMMdd:-1} /e:{yyyyMMdd:0} {other}";
        var cmd = CmdGenerator.Generate(JobOf(s));
        Assert.Contains("/d:%CB_実行日_yyyyMMdd% /f:%CB_1日前_yyyyMMdd% /e:%CB_実行日_yyyyMMdd% {other}\r\n", cmd);
        Assert.Contains("call :日付 CB_1日前_yyyyMMdd yyyyMMdd -1 || goto :中断\r\n", cmd);
        Assert.Equal(3, cmd.Split("call :日付").Length);
    }

    [Theory]
    [InlineData(OnError.Stop)]
    [InlineData(OnError.Continue)]
    public void Gotoの飛び先がすべて存在し重複しない(OnError onError)
    {
        var c = Exe("c");
        (c.OnError, c.Args) = (OnError.Continue, "{yyyyMMdd}");
        var a = Exe("a");
        a.OnError = onError;
        var lines = CmdGenerator.Generate(JobOf(a, c)).Split("\r\n");
        var labels = lines.Where(l => l.StartsWith(':')).ToList();
        Assert.Equal(labels.Count, labels.Distinct().Count());
        var jumps = lines.SelectMany(l => Jump().Matches(l)).Select(m => m.Groups[1].Value);
        Assert.All(jumps, j => Assert.Contains(j, labels));
    }
}
