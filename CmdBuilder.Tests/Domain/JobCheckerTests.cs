using CmdBuilder.Domain;

using static CmdBuilder.Tests.Samples;

namespace CmdBuilder.Tests.Domain;

public class JobCheckerTests
{
    [Test]
    public void チェックで問題を見つける()
    {
        var s = Exe("a😀");
        s.Args = "/x \"abc";
        s.TestArgs = "a&b";
        var m = JobChecker.Check(JobOf(s), null, null, _ => false, _ => true).Select(i => i.Message).ToList();
        foreach (var word in new[] { "Shift_JIS", "見つかりません", "閉じていません", "& |" })
            Assert.That(m.Any(x => x.Contains(word)), Is.True);
        var same = Exe("b", "/p");
        Assert.That(JobChecker.Check(JobOf(same), null, null, _ => true, _ => true).Select(i => i.Message), Is.EqualTo(["テスト引数が本番と同じです"]));
        same.Args = same.TestArgs = ""; // 引数を使わないexeには、いつも出さない
        Assert.That(JobChecker.Check(JobOf(same), null, null, _ => true, _ => true), Is.Empty);
    }

    [Test]
    public void 読み取れずに残った行は実行されないことを注意する()
    {
        var comment = new Step { Name = "前半の処理" };
        var unread = new Step { Name = Step.UnreadMark + "copy a b" };
        var issue = JobChecker.Check(JobOf(comment, unread), null, null, _ => true, _ => true).Single();
        Assert.That((issue.Step, issue.Severity), Is.EqualTo((unread, Severity.Warning)));
    }

    [TestCase(@"bin\a.exe", @"D:\job", null)]
    [TestCase(@"bin\none.exe", @"D:\job", "見つかりません")]
    [TestCase(@"bin\a.exe", null, "先に設定ファイルを保存")]
    [TestCase(@"%BIN%\a.exe", @"D:\job", "相対パスで指定")]
    [TestCase(@"\bin\a.exe", @"D:\job", "相対パスで指定")]
    [TestCase(@"%~dp0bin\a.exe", @"D:\job", "相対パスで指定")]
    [TestCase(@"%1\a.exe", @"D:\job", "相対パスで指定")]
    [TestCase(@"100%\..\bin\a.exe", @"D:\job", null)]
    public void 相対パスはcmdの場所を基準に調べる(string path, string? folder, string? expected)
    {
        var s = Exe("a");
        s.Path = path;
        var issues = JobChecker.Check(JobOf(s), null, folder, f => f == @"D:\job\bin\a.exe", _ => true);
        if (expected == null) Assert.That(issues, Is.Empty);
        else Assert.That(issues.Single().Message, Does.Contain(expected));
    }

    [TestCase(@"bin\none.exe", Severity.Error)]
    [TestCase(@"\\server\share\none.exe", Severity.Error)]
    [TestCase("//server/share/none.exe", Severity.Error)]
    [TestCase(@"D:\none.exe", Severity.Warning)] // 実行するサーバーにだけあるのかもしれない
    public void 見つからない実行ファイルはPCごとに違う場所でなければエラーにする(string path, Severity expected)
    {
        var s = Exe("a");
        s.Path = path;
        Assert.That(JobChecker.Check(JobOf(s), null, @"\\server\job", _ => false, _ => true).Select(i => (i.Severity, i.Field)).Single(), Is.EqualTo((expected, StepField.Path)));
        s.Enabled = false; // 実行しない行では調べない
        Assert.That(JobChecker.Check(JobOf(s), null, @"\\server\job", _ => false, _ => true), Is.Empty);
    }

    [TestCase("a.bat", "x^&y", Severity.Error)]
    [TestCase("a.exe", "x^&y", Severity.Warning)]
    [TestCase("a.bat", "\"x&y\"", null)]
    public void バッチが動かなくなる引数はエラーにする(string file, string args, Severity? expected)
    {
        var s = Exe("a");
        (s.Path, s.Args) = (@"D:\" + file, args);
        Assert.That(JobChecker.Check(JobOf(s), null, null, _ => true, _ => true).SingleOrDefault()?.Severity, Is.EqualTo(expected));
    }

    [TestCase("前半の処理", "", "", false, "")]
    [TestCase("前半の処理", "/x", "", true, "実行ファイルが未指定です")]
    [TestCase("前半の処理", "", "/t", true, "実行ファイルが未指定です")]
    [TestCase(" ", "", "", true, "名前か実行ファイルを入力してください")]
    public void 名前だけの行はコメントでほかの設定があれば指定し忘れとみなす(string name, string args, string test, bool isExe, string error)
    {
        var step = new Step { Name = name, Args = args, TestArgs = test };
        Assert.That(step.IsExe, Is.EqualTo(isExe));
        var errors = JobChecker.Check(JobOf(step), null, null, _ => true, _ => true).Where(i => i.Severity == Severity.Error);
        Assert.That(string.Join("/", errors.Select(i => i.Message)), Is.EqualTo(error));
    }

    [TestCase("", true)]
    [TestCase("logs", true)]
    [TestCase(@"..\logs\100%", true)]
    [TestCase(@"\\sv\share\logs", true)]
    [TestCase(@"%TEMP%\logs", false)]
    [TestCase(@"\logs", false)]
    [TestCase("a\"b", false)]
    public void 使えないログの出力先はエラーにする(string dir, bool ok)
    {
        var job = JobOf(Exe("a"));
        job.LogDir = dir;
        Assert.That(JobChecker.Check(job, null, null, _ => true, _ => true).Count == 0, Is.EqualTo(ok));
    }
}
