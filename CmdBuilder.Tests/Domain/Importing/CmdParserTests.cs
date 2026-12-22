using System.Text;

using CmdBuilder.Domain;
using CmdBuilder.Domain.Importing;

using Xunit;

namespace CmdBuilder.Tests.Domain.Importing;

public class CmdParserTests
{
    private static CmdImport Parse(params string[] lines) => CmdParser.Parse(string.Join("\r\n", lines), @"D:\jobs\サンプル.cmd");
    private static Step Only(CmdImport import) => Assert.Single(import.Job.Steps, s => s.IsExe);

    [Fact]
    public void よくある手書きのcmdを読み取る()
    {
        var import = Parse(
            "@echo off",
            "setlocal",
            "rem ===== 前半の処理 =====",
            "set BASE=D:\\batch",
            "set \"YMD=%date:~0,4%%date:~5,2%%date:~8,2%\"",
            "cd /d %~dp0",
            "echo 開始 >> run.log",
            "\"%BASE%\\ToolA.exe\" /env:prod /date:%YMD% >> run.log 2>&1",
            "if errorlevel 1 goto ERR",
            "call sub\\toolB.bat a \"b c\"",
            "if %errorlevel% neq 0 (",
            "  echo 失敗しました",
            "  exit /b 1",
            ")",
            "rem call D:\\old\\legacy.exe /x",
            "echo 正常終了",
            "exit /b 0",
            ":ERR",
            "echo エラー",
            "pause",
            "exit /b 1");

        Assert.Empty(import.Unread);
        Assert.Equal(["前半の処理", "ToolA", "toolB", "legacy"], import.Job.Steps.Select(s => s.Title));
        var (first, second, legacy) = (import.Job.Steps[1], import.Job.Steps[2], import.Job.Steps[3]);
        Assert.Equal((@"D:\batch\ToolA.exe", "/env:prod /date:{yyyyMMdd}", @"D:\jobs", OnError.Stop),
            (first.Path, first.Args, first.WorkDir, first.OnError));
        Assert.Equal((@"D:\jobs\sub\toolB.bat", "a \"b c\"", OnError.Stop), (second.Path, second.Args, second.OnError));
        Assert.False(legacy.Enabled);
        Assert.Equal("", first.TestArgs); // 本番の引数のままテストしてしまわないようにする
    }

    [Theory]
    [InlineData("if errorlevel 1 exit /b 1", OnError.Stop, "0")]
    [InlineData("if errorlevel 8 goto :eof", OnError.Stop, "0,1,2,3,4,5,6,7")] // 0以外の成功は表せないので知らせる
    [InlineData("if %ERRORLEVEL% GEQ 2 exit /b", OnError.Stop, "0,1")]
    [InlineData("if not \"%errorlevel%\"==\"0\" exit 1", OnError.Stop, "0")]
    [InlineData("if %errorlevel%==0 (echo OK) else (echo NG & exit /b 1)", OnError.Stop, "0")]
    [InlineData("if errorlevel 1 echo 失敗", OnError.Continue, "0")]
    [InlineData("echo 終わり", OnError.Continue, "0")]
    public void 直後の判定からエラー時の動きを決める(string check, OnError expected, string codes)
    {
        var import = Parse(@"D:\a.exe", check, @"D:\b.exe");
        Assert.Empty(import.Unread);
        Assert.Equal(expected, import.Job.Steps[0].OnError);
        Assert.Equal(codes != "0", import.Notes.Any(n => n.Contains($"終了コード {codes} を成功とみなしていました")));
        Assert.Equal(OnError.Stop, import.Job.Steps[1].OnError); // 最後の失敗は終了コードになる
    }

    [Theory]
    [InlineData(@"D:\a.exe /x || exit /b 1")]
    [InlineData(@"D:\a.exe /x || (echo NG & exit /b 1)")]
    [InlineData("D:\\a.exe /x || (\r\n echo NG\r\n exit /b 1\r\n)")]
    [InlineData("D:\\a.exe /x\r\nset RC=%errorlevel%\r\nif %RC% neq 0 exit /b %RC%")]
    [InlineData(@"D:\a.exe /x && D:\b.exe")]
    public void 失敗したら止まる書き方を読み取る(string text)
    {
        var import = Parse(text, @"D:\z.exe");
        Assert.Empty(import.Unread);
        Assert.Equal(("/x", OnError.Stop), (import.Job.Steps[0].Args, import.Job.Steps[0].OnError));
    }

    [Theory]
    [InlineData(@"start """" /wait ""D:\my app\a.exe"" /x", @"D:\my app\a.exe", "/x", "")]
    [InlineData(@"start /wait /d D:\work D:\app\a.exe /x", @"D:\app\a.exe", "/x", @"D:\work")]
    [InlineData(@"cmd /c ""D:\a.bat"" /x", @"D:\a.bat", "/x", "")]
    [InlineData(@"cd ..\tool & a.exe /x > nul 2>&1", @"D:\tool\a.exe", "/x", "")]
    [InlineData(@"pushd \\sv\share && call a.bat ""x > y""", @"\\sv\share\a.bat", "\"x > y\"", "")]
    [InlineData(@"D:\a.exe /p:50%% %1", @"D:\a.exe", "/p:50%% %1", "")]
    [InlineData("D:\\a.exe /x ^\r\n  /y", @"D:\a.exe", "/x /y", "")]
    [InlineData(@"D:\a.exe /in > out.csv", @"D:\a.exe", "/in > out.csv", "")]
    public void いろいろな起動のしかたを読み取る(string text, string path, string args, string workDir)
    {
        var import = Parse(text);
        Assert.Empty(import.Unread);
        var step = Only(import);
        Assert.Equal((path, args, workDir), (step.Path, step.Args, step.WorkDir));
    }

    [Theory]
    [InlineData("if exist D:\\x.csv D:\\a.exe")]
    [InlineData("for %%f in (*.csv) do D:\\a.exe %%f")]
    [InlineData("call :sub")]
    [InlineData("copy a.csv b.csv")]
    [InlineData("robocopy.exe a b")]
    [InlineData("%TOOL%\\a.exe")]
    [InlineData("D:\\a.exe | D:\\b.exe")]
    [InlineData("echo 1 > trigger.txt")]
    [InlineData("set /a N=1+1")]
    public void 読み取れない行は元の位置にコメントで残す(string line)
    {
        var import = Parse(@"D:\first.exe", line, @"D:\last.exe");
        Assert.Equal("2行目: " + line, Assert.Single(import.Unread));
        Assert.Equal(["first", Step.UnreadMark + line, "last"], import.Job.Steps.Select(s => s.Name));
        Assert.False(import.Job.Steps[1].IsExe);
    }

    [Fact]
    public void 失敗時の処理を読み切れなければ止める側に倒す()
    {
        var import = Parse(@"D:\a.exe", "if errorlevel 1 (", @"  D:\tool.exe", ")", @"D:\b.exe");
        Assert.Equal(OnError.Stop, import.Job.Steps[0].OnError);
        Assert.Contains("tool.exe", Assert.Single(import.Unread));
    }

    [Fact]
    public void 飛び先にexeがあれば中断とはみなさない()
    {
        var import = Parse(@"D:\a.exe", "if errorlevel 1 goto NEXT", @"D:\b.exe", ":NEXT", @"D:\c.exe");
        Assert.Contains("goto NEXT", Assert.Single(import.Unread));
    }

    [Fact]
    public void Gotoで飛ばす行とサブルーチンは実行する行にしない()
    {
        var import = Parse("goto MAIN", @"D:\skip.exe", ":MAIN", @"D:\a.exe", "exit /b", ":sub", @"D:\sub.exe");
        Assert.Equal("a", Only(import).Name);
        Assert.Equal(2, import.Unread.Count);
    }

    [Fact]
    public void 引き継げない環境変数と値の分からない変数を知らせる()
    {
        var import = Parse("set NLS_LANG=Japanese", "set /p KEY=入力", @"D:\a.exe %KEY%");
        Assert.Contains(import.Notes, n => n.Contains("NLS_LANG"));
        Assert.Contains(import.Notes, n => n.Contains("%KEY%"));
    }

    [Fact]
    public void 文字コードを見分ける()
    {
        const string text = "rem 処理の説明";
        Assert.Equal(text, CmdEncoding.Decode(CmdEncoding.Encoding.GetBytes(text)));
        Assert.Equal(text, CmdEncoding.Decode(Encoding.UTF8.GetBytes(text)));
        Assert.Equal(text, CmdEncoding.Decode([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text)]));
    }
}
