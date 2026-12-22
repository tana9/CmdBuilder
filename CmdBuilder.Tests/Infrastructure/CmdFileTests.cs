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

    [Fact]
    public void 書き出しはShiftJISとCRLF()
    {
        using var temp = new TempFolder();
        var file = Path.Combine(temp.Path, "job.cmd");
        Files.Write(file, CmdGenerator.Generate(JobOf(Exe("表"))));
        var bytes = File.ReadAllBytes(file);
        Assert.Contains("表.exe", CmdEncoding.Encoding.GetString(bytes));
        Assert.Equal(bytes.Count(b => b == '\n'), bytes.Count(b => b == '\r'));
    }

    // 実際のcmd.exeで動かす確認
    [Theory]
    [InlineData(0, false, 0, true)]
    [InlineData(-5, false, -5, false)]
    [InlineData(3, true, 3, true)]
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
        Assert.Matches(@"^サンプル & 100% \(全体\)!\.v2_\d{8}_\d{6}\.log$", Path.GetFileName(logFile)); // cmdと同じ名前になる
        var log = CmdEncoding.Encoding.GetString(File.ReadAllBytes(logFile));
        Assert.Equal(expected, code);
        Assert.Matches(@"ARG=\d{8}/1", log);
        Assert.Contains("[1] 先 & 100% (テスト)!", log);
        Assert.Equal(secondRuns, log.Contains("SECOND"));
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
        var (output, error) = (p.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken), p.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken));
        await p.WaitForExitAsync(TestContext.Current.CancellationToken);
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

    [Theory]
    [InlineData(5, 5)] // 最初の失敗の終了コードを返す
    [InlineData(-1, -1)]
    [InlineData(0, 7)]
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
        Assert.Equal(expected, exit);
        Assert.True(File.Exists(Path.Combine(dir, "ran.txt")));
        Assert.Contains("失敗しましたが継続します [2] second", output);
        Assert.Contains("異常終了: 最後まで実行しました", output);
    }

    [Fact]
    public async Task すべて成功すれば0を返す()
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        Files.Write(Path.Combine(dir, "job.cmd"), CmdGenerator.Generate(JobOf(Leaves(dir, Path.Combine(dir, "a.cmd")))));
        var (exit, output) = await RunAsync(Path.Combine(dir, "job.cmd"));
        Assert.Equal(0, exit);
        Assert.Contains("正常終了", output);
    }

    [Fact]
    public async Task ログに書けなければexeを動かさずに失敗を返す()
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        var job = JobOf(Leaves(dir, Path.Combine(dir, "a.cmd")));
        job.LogDir = Path.Combine(dir, "a.cmd", "logs"); // ファイルの中にはフォルダーを作れない
        Files.Write(Path.Combine(dir, "job.cmd"), CmdGenerator.Generate(job));
        var (code, output) = await RunAsync(Path.Combine(dir, "job.cmd"));
        Assert.Equal(1, code);
        Assert.Contains("ログに書けない", output);
        Assert.False(File.Exists(Path.Combine(dir, "ran.txt")));
    }

    [Fact]
    public async Task 日付を取得できなければexeを動かさずに失敗を返す()
    {
        using var temp = new TempFolder("表 & 100%(^");
        var dir = temp.Path;
        var job = JobOf(Leaves(dir, Path.Combine(dir, "a.cmd")));
        job.Steps[0].Args = "{yyyyMMdd}";
        Files.Write(Path.Combine(dir, "job.cmd"), CmdGenerator.Generate(job));
        var (code, output) = await RunAsync(Path.Combine(dir, "job.cmd"), path: Environment.SystemDirectory); // PowerShellが見つからない
        Assert.Equal(1, code);
        Assert.Contains("日付を取得できない", output);
        Assert.False(File.Exists(Path.Combine(dir, "ran.txt")));
    }

    [Fact]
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
        Assert.Equal(0, code);
        Assert.Matches(@"^ARG=\[""x & y"" \d{4}/\d\d/\d\d\]", File.ReadAllText(Path.Combine(dir, "server", "bin", "ran.txt")));
        Assert.Single(Directory.GetFiles(Path.Combine(dir, "server", "jobs", "logs")));
    }

    [Fact]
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
        Assert.Equal(9009, code);
        Assert.Equal([new TestStarted(1), new TestSucceeded(1, "0"), new TestStarted(2), new TestFailed(2, "9009")],
            output.Split("\r\n").Select(l => TestOutput.Parse(l).Progress).OfType<TestProgress>());
        Assert.False(Directory.Exists(Path.Combine(dir, "logs")));
    }

    [Fact]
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
        Assert.False(Files.IsInUse(main));

        var run = RunAsync(main + "\" \"b c");
        for (var i = 0; i < 100 && !File.Exists(Path.Combine(dir, "started.txt")); i++) await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.True(Files.IsInUse(main));
        Assert.ThrowsAny<Exception>(() => Files.Write(main, "@exit /b 5\r\n"));
        Assert.Equal(before, Files.Read(main));
        Assert.False(File.Exists(main + ".tmp"));

        File.WriteAllText(Path.Combine(dir, "go.txt"), "");
        Assert.Equal(0, (await run).Code);
        Assert.StartsWith("ARG=[\"b c\"]", File.ReadAllText(Path.Combine(dir, "ran.txt")));
        Assert.False(Files.IsInUse(main));
        Files.Write(main, "@exit /b 5\r\n");
        Assert.Equal(5, (await RunAsync(main)).Code);
    }

    [Fact]
    public void まだないcmdは使用中ではない() => Assert.False(Files.IsInUse(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.cmd")));
}
