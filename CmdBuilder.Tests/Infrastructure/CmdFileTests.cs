using System.Diagnostics;

using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Domain.Generation;
using CmdBuilder.Infrastructure;

using static CmdBuilder.Tests.Samples;

namespace CmdBuilder.Tests.Infrastructure;

public class CmdFileTests
{
    private static readonly CmdFileStore Files = new();

    [Test]
    public void 書き出しはShiftJISとCRLF()
    {
        using var temp = new TempFolder();
        var file = Path.Combine(temp.Path, "job.cmd");
        Files.Write(file, CmdGenerator.Generate(JobOf(Exe("表"))));
        var bytes = File.ReadAllBytes(file);
        Assert.That(CmdEncoding.Encoding.GetString(bytes), Does.Contain("表.exe"));
        Assert.That(bytes.Count(b => b == '\r'), Is.EqualTo(bytes.Count(b => b == '\n')));
    }

    // 実際のcmd.exeで動かす確認
    [TestCase(0, false, 0, true)]
    [TestCase(-5, false, -5, false)]
    [TestCase(3, true, 3, true)]
    public async Task 生成したcmdをcmd_exeで実行する(int childCode, bool continueOnError, int expected, bool secondRuns)
    {
        using var temp = new TempFolder("表 & 100%(");
        var dir = temp.Path;
        Step Bat(string name, string body)
        {
            var path = Path.Combine(dir, name + ".cmd");
            Files.Write(path, "@echo off\r\n" + body + "\r\n");
            return new Step { Name = name + " & 100% (テスト)!\n/? & exit 9 | <x> 100% ^\n/?", Path = path, Args = "{yyyyMMdd} 1" };
        }
        var first = Bat("先", $"echo ARG=%1/%2\r\nexit /b {childCode}");
        first.OnError = continueOnError ? OnError.Continue : OnError.Stop;
        var job = JobOf(first, Bat("後", "echo SECOND"));
        var main = Path.Combine(dir, "サンプル & 100% (全体)!.v2.cmd");
        Files.Write(main, CmdGenerator.Generate(job));
        var (code, _) = await RunAsync(main);
        var logFile = Directory.GetFiles(Path.Combine(dir, "logs")).Single();
        Assert.That(Path.GetFileName(logFile), Does.Match(@"^サンプル & 100% \(全体\)!\.v2_\d{8}_\d{6}\.log$")); // cmdと同じ名前になる
        var log = CmdEncoding.Encoding.GetString(File.ReadAllBytes(logFile));
        Assert.That(code, Is.EqualTo(expected));
        Assert.That(log, Does.Match(@"ARG=\d{8}/1"));
        Assert.That(log, Does.Contain("[1] 先 & 100% (テスト)!"));
        Assert.That(log.Contains("SECOND"), Is.EqualTo(secondRuns));
    }

    private static async Task<(int Code, string Output)> RunAsync(string cmd, string? path = null)
    {
        var info = new ProcessStartInfo("cmd.exe", $"/d /s /c \"\"{cmd}\"\"")
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = CmdEncoding.Encoding,
        };
        if (path != null) info.Environment["PATH"] = path;
        using var p = Process.Start(info)!;
        var (output, error) = (p.StandardOutput.ReadToEndAsync(), p.StandardError.ReadToEndAsync());
        await p.WaitForExitAsync();
        await error;
        return (p.ExitCode, await output);
    }

    // 動いたことが分かるよう、作業フォルダーに ran.txt を残すバッチ
    private static Step Leaves(string folder, string path)
    {
        Directory.CreateDirectory(folder);
        Files.Write(Path.Combine(folder, "a.cmd"), "@echo ARG=[%*]> ran.txt\r\n");
        return new Step { Name = "a", Path = path };
    }

    [TestCase(5, 5)] // 最初の失敗の終了コードを返す
    [TestCase(-1, -1)]
    [TestCase(0, 7)]
    public async Task 失敗しても次へ進み最後に失敗の終了コードを返す(int code, int expected)
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        Step Bat(string name, int exit)
        {
            Files.Write(Path.Combine(dir, name + ".cmd"), $"@exit /b {exit}\r\n");
            return new Step { Name = name, Path = Path.Combine(dir, name + ".cmd") };
        }
        var job = JobOf(Bat("first", code), Bat("second", 7), Leaves(dir, Path.Combine(dir, "a.cmd")));
        Files.Write(Path.Combine(dir, "job.cmd"), CmdGenerator.Generate(job));
        var (exit, output) = await RunAsync(Path.Combine(dir, "job.cmd"));
        Assert.That(exit, Is.EqualTo(expected));
        Assert.That(Path.Combine(dir, "ran.txt"), Does.Exist);
        Assert.That(output, Does.Contain("失敗しましたが継続します [2] second"));
        Assert.That(output, Does.Contain("異常終了: 最後まで実行しました"));
    }

    [TestCase("copy", "a.txt b.txt", 0)]
    [TestCase("copy", "none.txt b.txt", 1)]
    [TestCase("robocopy", "from to", 0)] // コピーすると1を返すが、成功
    [TestCase("robocopy", "none to", 16)]
    [TestCase("rd", "none", 2)] // そのままでは、失敗しても0になる
    [TestCase("rd", "/s /q from", 0)]
    [TestCase("del", "from\\*.*", 1)] // 確認を求められても止まらない
    [TestCase("net", "use", 0)]
    [CancelAfter(60_000)]
    public async Task Windowsのコマンドをcmdの場所で動かす(string name, string args, int expected)
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        File.WriteAllText(Path.Combine(dir, "a.txt"), "a");
        Directory.CreateDirectory(Path.Combine(dir, "from"));
        File.WriteAllText(Path.Combine(dir, "from", "c.txt"), "c");
        Files.Write(Path.Combine(dir, "job.cmd"), CmdGenerator.Generate(JobOf(new Step { Name = "処理A", Path = name, Args = args })));
        var (exit, output) = await RunAsync(Path.Combine(dir, "job.cmd"));
        Assert.That(exit, Is.EqualTo(expected), output);
        if ((name, expected) == ("copy", 0)) Assert.That(Path.Combine(dir, "b.txt"), Does.Exist);
        if ((name, expected) == ("robocopy", 0)) Assert.That(Path.Combine(dir, "to", "c.txt"), Does.Exist);
    }

    [Test]
    public async Task すべて成功すれば0を返す()
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        Files.Write(Path.Combine(dir, "job.cmd"), CmdGenerator.Generate(JobOf(Leaves(dir, Path.Combine(dir, "a.cmd")))));
        var (exit, output) = await RunAsync(Path.Combine(dir, "job.cmd"));
        Assert.That(exit, Is.Zero);
        Assert.That(output, Does.Contain("正常終了"));
    }

    [Test]
    public async Task ログに書けなければexeを動かさずに失敗を返す()
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        var job = JobOf(Leaves(dir, Path.Combine(dir, "a.cmd")));
        job.LogDir = Path.Combine(dir, "a.cmd", "logs"); // ファイルの中にはフォルダーを作れない
        Files.Write(Path.Combine(dir, "job.cmd"), CmdGenerator.Generate(job));
        var (code, output) = await RunAsync(Path.Combine(dir, "job.cmd"));
        Assert.That(code, Is.EqualTo(1));
        Assert.That(output, Does.Contain("ログに書けない"));
        Assert.That(Path.Combine(dir, "ran.txt"), Does.Not.Exist);
    }

    [Test]
    public async Task 日付を取得できなければexeを動かさずに失敗を返す()
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        var job = JobOf(Leaves(dir, Path.Combine(dir, "a.cmd")));
        job.Steps[0].Args = "{yyyyMMdd}";
        Files.Write(Path.Combine(dir, "job.cmd"), CmdGenerator.Generate(job));
        var (code, output) = await RunAsync(Path.Combine(dir, "job.cmd"), path: Environment.SystemDirectory); // PowerShellが見つからない
        Assert.That(code, Is.EqualTo(1));
        Assert.That(output, Does.Contain("日付を取得できない"));
        Assert.That(Path.Combine(dir, "ran.txt"), Does.Not.Exist);
    }

    [Test]
    public async Task 相対パスならフォルダーごと移しても動く()
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        var job = JobOf(Leaves(Path.Combine(dir, "pc", "bin"), @"..\bin\a.cmd"));
        job.Steps[0].Args = "\"x & y\" {yyyy/MM/dd:-1}";
        Directory.CreateDirectory(Path.Combine(dir, "pc", "jobs"));
        Files.Write(Path.Combine(dir, "pc", "jobs", "job.cmd"), CmdGenerator.Generate(job));
        Directory.Move(Path.Combine(dir, "pc"), Path.Combine(dir, "server"));
        var (code, _) = await RunAsync(Path.Combine(dir, "server", "jobs", "job.cmd"));
        Assert.That(code, Is.Zero);
        Assert.That(File.ReadAllText(Path.Combine(dir, "server", "bin", "ran.txt")), Does.Match(@"^ARG=\[""x & y"" \d{4}/\d\d/\d\d\]"));
        Assert.That(Directory.GetFiles(Path.Combine(dir, "server", "jobs", "logs")), Has.Exactly(1).Items);
    }

    [Test]
    public async Task テスト用のcmdは進み具合を伝える()
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        var ok = Leaves(dir, Path.Combine(dir, "a.cmd"));
        ok.TestArgs = "{yyyyMMdd}";
        var none = new Step { Name = "無い", Path = Path.Combine(dir, "none.exe"), OnError = OnError.Stop };
        var job = JobOf(new Step { Name = "見出し" }, ok, none);
        Files.Write(Path.Combine(dir, "test.cmd"), CmdGenerator.GenerateRun(job, [ok, none], testArgs: true));
        var (code, output) = await RunAsync(Path.Combine(dir, "test.cmd"));
        Assert.That(code, Is.EqualTo(9009));
        Assert.That(output.Split("\r\n").Select(l => TestOutput.Parse(l).Progress).OfType<TestProgress>(),
            Is.EqualTo<TestProgress>([new TestStarted(1), new TestSucceeded(1, "0"), new TestStarted(2), new TestFailed(2, "9009")]));
        Assert.That(Path.Combine(dir, "logs"), Does.Not.Exist);
    }

    [Test]
    public async Task 実行中は置き換えられず最後まで正しく動く()
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        Files.Write(Path.Combine(dir, "slow.cmd"), "@echo off\r\necho x> started.txt\r\n:wait\r\nif exist go.txt exit /b 0\r\nping -n 2 127.0.0.1 >nul\r\ngoto wait\r\n");
        var job = JobOf(new Step { Name = "slow", Path = "slow.cmd" }, Leaves(dir, "a.cmd"));
        job.Steps[1].Args = "%1"; // cmdに渡された引数も使える
        var main = Path.Combine(dir, "100% & (x)!.cmd");
        var before = CmdGenerator.Generate(job);
        Files.Write(main, before);
        Assert.That(Files.IsInUse(main), Is.False);

        var run = RunAsync(main + "\" \"b c");
        for (var i = 0; i < 100 && !File.Exists(Path.Combine(dir, "started.txt")); i++) await Task.Delay(100);
        Assert.That(Files.IsInUse(main), Is.True);
        Assert.Catch<Exception>(() => Files.Write(main, "@exit /b 5\r\n"));
        Assert.That(Files.Read(main), Is.EqualTo(before));
        Assert.That(main + ".tmp", Does.Not.Exist);

        File.WriteAllText(Path.Combine(dir, "go.txt"), "");
        Assert.That((await run).Code, Is.Zero);
        Assert.That(File.ReadAllText(Path.Combine(dir, "ran.txt")), Does.StartWith("ARG=[\"b c\"]"));
        Assert.That(Files.IsInUse(main), Is.False);
        Files.Write(main, "@exit /b 5\r\n");
        Assert.That((await RunAsync(main)).Code, Is.EqualTo(5));
    }

    [Test]
    public void まだないcmdは使用中ではない() => Assert.That(Files.IsInUse(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.cmd")), Is.False);
}
