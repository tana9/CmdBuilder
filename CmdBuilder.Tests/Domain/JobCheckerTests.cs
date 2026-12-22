using CmdBuilder.Domain;

using Xunit;

using static CmdBuilder.Tests.Samples;

namespace CmdBuilder.Tests.Domain;

public class JobCheckerTests
{
    [Fact]
    public void チェックで問題を見つける()
    {
        var s = Exe("a😀");
        s.Args = "/x \"abc";
        s.TestArgs = "a&b";
        var m = JobChecker.Check(JobOf(s), null, null, _ => false, _ => true).Select(i => i.Message).ToList();
        foreach (var word in new[] { "Shift_JIS", "見つかりません", "閉じていません", "& |" })
            Assert.Contains(m, x => x.Contains(word));
        var same = Exe("b", "/p");
        Assert.Equal(["テスト引数が本番と同じです"], JobChecker.Check(JobOf(same), null, null, _ => true, _ => true).Select(i => i.Message));
        same.Args = same.TestArgs = ""; // 引数を使わないexeには、いつも出さない
        Assert.Empty(JobChecker.Check(JobOf(same), null, null, _ => true, _ => true));
    }

    [Fact]
    public void 読み取れずに残った行は実行されないことを注意する()
    {
        var comment = new Step { Name = "前半の処理" };
        var unread = new Step { Name = Step.UnreadMark + "copy a b" };
        var issue = Assert.Single(JobChecker.Check(JobOf(comment, unread), null, null, _ => true, _ => true));
        Assert.Equal((unread, Severity.Warning), (issue.Step, issue.Severity));
    }

    [Theory]
    [InlineData(@"bin\a.exe", @"D:\job", null)]
    [InlineData(@"bin\none.exe", @"D:\job", "見つかりません")]
    [InlineData(@"bin\a.exe", null, "先に設定ファイルを保存")]
    [InlineData(@"%BIN%\a.exe", @"D:\job", "相対パスで指定")]
    [InlineData(@"\bin\a.exe", @"D:\job", "相対パスで指定")]
    [InlineData(@"%~dp0bin\a.exe", @"D:\job", "相対パスで指定")]
    [InlineData(@"%1\a.exe", @"D:\job", "相対パスで指定")]
    [InlineData(@"100%\..\bin\a.exe", @"D:\job", null)]
    public void 相対パスはcmdの場所を基準に調べる(string path, string? folder, string? expected)
    {
        var s = Exe("a");
        s.Path = path;
        var issues = JobChecker.Check(JobOf(s), null, folder, f => f == @"D:\job\bin\a.exe", _ => true);
        if (expected == null) Assert.Empty(issues);
        else Assert.Contains(expected, Assert.Single(issues).Message);
    }

    [Theory]
    [InlineData(@"bin\none.exe", Severity.Error)]
    [InlineData(@"\\server\share\none.exe", Severity.Error)]
    [InlineData("//server/share/none.exe", Severity.Error)]
    [InlineData(@"D:\none.exe", Severity.Warning)] // 実行するサーバーにだけあるのかもしれない
    public void 見つからない実行ファイルはPCごとに違う場所でなければエラーにする(string path, Severity expected)
    {
        var s = Exe("a");
        s.Path = path;
        Assert.Equal((expected, StepField.Path), JobChecker.Check(JobOf(s), null, @"\\server\job", _ => false, _ => true).Select(i => (i.Severity, i.Field)).Single());
        s.Enabled = false; // 実行しない行では調べない
        Assert.Empty(JobChecker.Check(JobOf(s), null, @"\\server\job", _ => false, _ => true));
    }

    [Theory]
    [InlineData("a.bat", "x^&y", Severity.Error)]
    [InlineData("a.exe", "x^&y", Severity.Warning)]
    [InlineData("a.bat", "\"x&y\"", null)]
    public void バッチが動かなくなる引数はエラーにする(string file, string args, Severity? expected)
    {
        var s = Exe("a");
        (s.Path, s.Args) = (@"D:\" + file, args);
        Assert.Equal(expected, JobChecker.Check(JobOf(s), null, null, _ => true, _ => true).SingleOrDefault()?.Severity);
    }

    [Theory]
    [InlineData("前半の処理", "", "", false, "")]
    [InlineData("前半の処理", "/x", "", true, "実行ファイルが未指定です")]
    [InlineData("前半の処理", "", "/t", true, "実行ファイルが未指定です")]
    [InlineData(" ", "", "", true, "名前か実行ファイルを入力してください")]
    public void 名前だけの行はコメントでほかの設定があれば指定し忘れとみなす(string name, string args, string test, bool isExe, string error)
    {
        var step = new Step { Name = name, Args = args, TestArgs = test };
        Assert.Equal(isExe, step.IsExe);
        var errors = JobChecker.Check(JobOf(step), null, null, _ => true, _ => true).Where(i => i.Severity == Severity.Error);
        Assert.Equal(error, string.Join("/", errors.Select(i => i.Message)));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("logs", true)]
    [InlineData(@"..\logs\100%", true)]
    [InlineData(@"\\sv\share\logs", true)]
    [InlineData(@"%TEMP%\logs", false)]
    [InlineData(@"\logs", false)]
    [InlineData("a\"b", false)]
    public void 使えないログの出力先はエラーにする(string dir, bool ok)
    {
        var job = JobOf(Exe("a"));
        job.LogDir = dir;
        Assert.Equal(ok, JobChecker.Check(job, null, null, _ => true, _ => true).Count == 0);
    }
}
