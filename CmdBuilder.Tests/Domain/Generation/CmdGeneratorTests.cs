using System.Text.RegularExpressions;

using CmdBuilder.Domain;
using CmdBuilder.Domain.Generation;

using static CmdBuilder.Tests.Samples;

namespace CmdBuilder.Tests.Domain.Generation;

public partial class CmdGeneratorTests
{
    [GeneratedRegex(@"(?:goto|call) (:\w+)")]
    private static partial Regex Jump();

    [Test]
    public void 先頭の一覧で処理の流れが分かる()
    {
        var (a, b, off) = (Exe("処理A"), Exe("処理B"), Exe("処理C"));
        (b.OnError, off.Enabled) = (OnError.Continue, false);
        a.Name += "\n補足1\n\n補足2 100%";
        off.Name += "\r\n今は使わない";
        var cmd = CmdGenerator.Generate(JobOf(new Step { Name = "全体" }, a, b, off));
        Assert.That(cmd, Does.Contain("""
            rem   ■ 全体
            rem    [1] 処理A (失敗したら中断) … 補足1
            rem    [2] 処理B
            rem    [3] 処理C (無効。実行しない) … 今は使わない

            """.ReplaceLineEndings("\r\n")));
        Assert.That(cmd, Does.Contain("rem [1] 処理A\r\nrem 説明: 補足1\r\nrem     - 補足2 100%%\r\n"));
        Assert.That(cmd, Does.Contain("rem [3] 処理C (無効。実行しない)\r\nrem 説明: 今は使わない\r\n"));
        Assert.That(cmd, Does.Not.Contain("処理C.exe"));
        Assert.That(CmdGenerator.IsGenerated(cmd), Is.True);
        Assert.That(cmd, Does.Contain("「失敗したら中断」の処理が失敗したときは"));
        Assert.That(CmdGenerator.Generate(JobOf(b)), Does.Not.Contain("失敗したら中断")); // 中断する行がなければ触れない
    }

    [Test]
    public void 各ステップがcmdのどの行かが分かる()
    {
        var (a, off) = (Exe("処理A"), Exe("処理C"));
        (off.Enabled, off.Name) = (false, "処理C\n今は使わない");
        a.Args = "{yyyyMMdd}"; // 前に日付の行が入っても、ずれない
        var cmd = CmdGenerator.GenerateWithLines(JobOf(new Step { Name = "全体" }, a, off));
        var all = cmd.Text.Split("\r\n");
        var parts = cmd.StepLines.Select(r => all[(r.First - 1)..(r.First - 1 + r.Count)]).ToList();
        Assert.That(parts, Has.Count.EqualTo(3));
        Assert.That(parts[0][1], Is.EqualTo("rem ■ 全体"));
        Assert.That(parts[0], Has.Length.EqualTo(3));
        Assert.That(parts[1][1], Is.EqualTo("rem [1] 処理A"));
        Assert.That(parts[1][^1], Does.StartWith("call :終了"));
        Assert.That(parts[2], Is.EqualTo(["rem [2] 処理C (無効。実行しない)", "rem 説明: 今は使わない"]));
    }

    [Test]
    public void 以前の形で生成したcmdも見分ける()
        => Assert.That(CmdGenerator.IsGenerated("@echo off\r\nrem  CmdBuilderで生成したファイルです。直接編集しないでください。\r\n"), Is.True);

    [Test]
    public void 並び順どおりに出力しバッチにはcallを付ける()
    {
        var bat = Exe("b");
        bat.Path = @"D:\batch\b.cmd";
        var cmd = CmdGenerator.Generate(JobOf(bat, Exe("a")));
        var first = cmd.IndexOf("set \"CB_EXE=D:\\batch\\b.cmd\"\r\nset \"CB_FOLDER=D:\\batch\"\r\ncall :開始 && >>\"%CB_LOG%\" 2>&1 call \"%%CB_EXE%%\" /p\r\n");
        var second = cmd.IndexOf("set \"CB_EXE=D:\\batch\\a.exe\"\r\nset \"CB_FOLDER=D:\\batch\"\r\ncall :開始 && >>\"%CB_LOG%\" 2>&1 \"%CB_EXE%\" /p\r\n");
        Assert.That(first, Is.GreaterThan(0).And.LessThan(second));
    }

    [TestCase(@"bin\a.exe", @"%~dp0bin\a.exe", @"%~dp0bin")]
    [TestCase(@"..\bin\a.exe", @"%~dp0..\bin\a.exe", @"%~dp0..\bin")]
    [TestCase("a.exe", "%~dp0a.exe", "%~dp0")]
    public void 相対パスはcmdのある場所を基準にする(string path, string exe, string folder)
    {
        var s = Exe("a");
        s.Path = path;
        var job = JobOf(s);
        job.LogDir = @"D:\logs";
        var cmd = CmdGenerator.Generate(job);
        Assert.That(cmd, Does.Contain($"set \"CB_EXE={exe}\"\r\nset \"CB_FOLDER={folder}\"\r\n"));
        Assert.That(cmd, Does.Contain("%~dp0 は、このcmdのあるフォルダーを表します。"));
        s.Path = @"D:\a.exe";
        Assert.That(CmdGenerator.Generate(job), Does.Not.Contain("%~dp0"));
    }
    [Test]
    public void テスト用cmdに本番の引数と対象外のステップは入らない()
    {
        var a = Exe("a", "/env:test");
        a.Args = "/env:prod";
        var cmd = CmdGenerator.GenerateRun(JobOf(a, Exe("b")), [a], testArgs: true);
        Assert.That(cmd, Does.Contain("\"%CB_EXE%\" /env:test\r\n"));
        Assert.That(cmd, Does.Not.Contain("/env:prod"));
        Assert.That(cmd, Does.Not.Contain("b.exe"));
    }

    [Test]
    public void テスト引数が空なら引数なしで動かす()
    {
        var s = Exe("a", "");
        Assert.That(CmdGenerator.GenerateRun(JobOf(s), [s], testArgs: true), Does.Contain("\"%CB_EXE%\"\r\n"));
    }

    [Test]
    public void 日付の指定は変数に置き換わり同じ指定はまとめる()
    {
        var s = Exe("a");
        s.Args = "/d:{yyyyMMdd} /f:{yyyyMMdd:-1} /e:{yyyyMMdd:0} {other}";
        var cmd = CmdGenerator.Generate(JobOf(s));
        Assert.That(cmd, Does.Contain("/d:%CB_実行日_yyyyMMdd% /f:%CB_1日前_yyyyMMdd% /e:%CB_実行日_yyyyMMdd% {other}\r\n"));
        Assert.That(cmd, Does.Contain("call :日付 CB_1日前_yyyyMMdd yyyyMMdd -1 || goto :中断\r\n"));
        Assert.That(cmd.Split("call :日付"), Has.Length.EqualTo(3));
    }

    [TestCase(OnError.Stop)]
    [TestCase(OnError.Continue)]
    public void Gotoの飛び先がすべて存在し重複しない(OnError onError)
    {
        var c = Exe("c");
        (c.OnError, c.Args) = (OnError.Continue, "{yyyyMMdd}");
        var a = Exe("a");
        a.OnError = onError;
        var lines = CmdGenerator.Generate(JobOf(a, c)).Split("\r\n");
        var labels = lines.Where(l => l.StartsWith(':')).ToList();
        Assert.That(labels.Distinct().Count(), Is.EqualTo(labels.Count));
        var jumps = lines.SelectMany(l => Jump().Matches(l)).Select(m => m.Groups[1].Value);
        Assert.That(jumps.Except(labels), Is.Empty);
    }
}
