using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Domain.Generation;
using CmdBuilder.Presentation.ViewModels;

using static CmdBuilder.Tests.Samples;

namespace CmdBuilder.Tests.Domain;

public class ShellCommandTests
{
    private static Step Command(string name, string args) => new() { Name = "処理A", Path = name, Args = args };

    [TestCase(@"net use X: \\sv\share", "net", @"use X: \\sv\share")]
    [TestCase("NET.EXE use", "NET", "use")]
    [TestCase("del/q a.txt", "del", "/q a.txt")]
    [TestCase("copy", "copy", "")]
    public void 一行のコマンドを名前と引数に分ける(string line, string name, string args)
        => Assert.That(ShellCommand.Split(line), Is.EqualTo((name, args)));

    [TestCase(@"D:\bin\net.exe use")]
    [TestCase("tar/x.exe")]
    [TestCase("copy.cmd")]
    [TestCase("network")]
    public void ファイルの指定はコマンドとみなさない(string line) => Assert.That(ShellCommand.Split(line), Is.Null);

    [Test]
    public void 場所を調べず保存する前に動かすときだけ作業フォルダーを求める()
    {
        var job = JobOf(Command("copy", "a.txt b.txt"), Command("net", "use"));
        Assert.That(JobChecker.Check(job, null, null, _ => false, _ => false), Is.Empty);
        Assert.That(JobChecker.Check(job, job.Steps, @"D:\jobs", _ => false, _ => false), Is.Empty);
        var issue = JobChecker.Check(job, job.Steps, null, _ => false, _ => false).Single();
        Assert.That((issue.Step, issue.Severity, issue.Field), Is.EqualTo((job.Steps[0], Severity.Error, StepField.WorkDir)));

        var joined = JobChecker.Check(JobOf(Command("net use X:", "")), null, null, _ => false, _ => false).Single();
        Assert.That(joined.Message, Does.Contain("引数の欄"));
    }

    [Test]
    public void 場所を直してもコマンドの名前は変えない()
    {
        var job = JobOf(Command("copy", "a b"), Command("net", "use"), new Step { Path = @"bin\a.exe" });
        PathConverter.Detach(job, @"D:\jobs");
        Assert.That(job.Steps.Select(s => (s.Path, s.WorkDir)),
            Is.EqualTo([("copy", @"D:\jobs"), ("net", ""), (@"D:\jobs\bin\a.exe", "")]));
    }

    [Test]
    public void Netは共有に移らずに動かす()
    {
        var cmd = CmdGenerator.Generate(JobOf(Command("net", @"use Z: \\sv\share")));
        Assert.That(cmd, Does.Contain("set \"CB_FOLDER=%SystemRoot%\""));
        Assert.That(cmd, Does.Contain(@"2>&1 <nul net use Z: \\sv\share"));
        Assert.That(CmdGenerator.Generate(JobOf(Command("copy", "a b"))), Does.Contain("set \"CB_FOLDER=%~dp0\""));
        Assert.That(CmdGenerator.Generate(JobOf(Command("timeout", "/t 1"))), Does.Not.Contain("<nul timeout"));
    }

    [Test]
    public void 一行で入力したコマンドは引数の欄に分ける()
    {
        var step = new StepViewModel { Path = @"net use X: \\sv\share" };
        step.FillName();
        Assert.That((step.Name, step.Path, step.Args), Is.EqualTo(("net use", "net", @"use X: \\sv\share")));
        step.FillName();
        Assert.That(step.Args, Is.EqualTo(@"use X: \\sv\share"));
    }
}
