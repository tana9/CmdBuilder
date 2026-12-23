using System.Text;

using CmdBuilder.Domain;
using CmdBuilder.Domain.Importing;

namespace CmdBuilder.Tests.Domain.Importing;

public class CmdParserTests
{
    private static CmdImport Parse(params string[] lines) => CmdParser.Parse(string.Join("\r\n", lines), @"D:\jobs\サンプル.cmd");
    private static Step Only(CmdImport import) => import.Job.Steps.Single(s => s.IsExe);

    [Test]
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

        Assert.That(import.Unread, Is.Empty);
        Assert.That(import.Job.Steps.Select(s => s.Title), Is.EqualTo(["前半の処理", "ToolA", "toolB", "legacy"]));
        var (first, second, legacy) = (import.Job.Steps[1], import.Job.Steps[2], import.Job.Steps[3]);
        Assert.That((first.Path, first.Args, first.WorkDir, first.OnError),
            Is.EqualTo((@"D:\batch\ToolA.exe", "/env:prod /date:{yyyyMMdd}", @"D:\jobs", OnError.Stop)));
        Assert.That((second.Path, second.Args, second.OnError), Is.EqualTo((@"D:\jobs\sub\toolB.bat", "a \"b c\"", OnError.Stop)));
        Assert.That(legacy.Enabled, Is.False);
        Assert.That(first.TestArgs, Is.Empty); // 本番の引数のままテストしてしまわないようにする
    }

    [TestCase("if errorlevel 1 exit /b 1", OnError.Stop, "0")]
    [TestCase("if errorlevel 8 goto :eof", OnError.Stop, "0,1,2,3,4,5,6,7")] // 0以外の成功は表せないので知らせる
    [TestCase("if %ERRORLEVEL% GEQ 2 exit /b", OnError.Stop, "0,1")]
    [TestCase("if not \"%errorlevel%\"==\"0\" exit 1", OnError.Stop, "0")]
    [TestCase("if %errorlevel%==0 (echo OK) else (echo NG & exit /b 1)", OnError.Stop, "0")]
    [TestCase("if errorlevel 1 echo 失敗", OnError.Continue, "0")]
    [TestCase("echo 終わり", OnError.Continue, "0")]
    public void 直後の判定からエラー時の動きを決める(string check, OnError expected, string codes)
    {
        var import = Parse(@"D:\a.exe", check, @"D:\b.exe");
        Assert.That(import.Unread, Is.Empty);
        Assert.That(import.Job.Steps[0].OnError, Is.EqualTo(expected));
        Assert.That(import.Notes.Any(n => n.Contains($"終了コード {codes} を成功とみなしていました")), Is.EqualTo(codes != "0"));
        Assert.That(import.Job.Steps[1].OnError, Is.EqualTo(OnError.Stop)); // 最後の失敗は終了コードになる
    }

    [TestCase(@"D:\a.exe /x || exit /b 1")]
    [TestCase(@"D:\a.exe /x || (echo NG & exit /b 1)")]
    [TestCase("D:\\a.exe /x || (\r\n echo NG\r\n exit /b 1\r\n)")]
    [TestCase("D:\\a.exe /x\r\nset RC=%errorlevel%\r\nif %RC% neq 0 exit /b %RC%")]
    [TestCase(@"D:\a.exe /x && D:\b.exe")]
    public void 失敗したら止まる書き方を読み取る(string text)
    {
        var import = Parse(text, @"D:\z.exe");
        Assert.That(import.Unread, Is.Empty);
        Assert.That((import.Job.Steps[0].Args, import.Job.Steps[0].OnError), Is.EqualTo(("/x", OnError.Stop)));
    }

    [TestCase(@"start """" /wait ""D:\my app\a.exe"" /x", @"D:\my app\a.exe", "/x", "")]
    [TestCase(@"start /wait /d D:\work D:\app\a.exe /x", @"D:\app\a.exe", "/x", @"D:\work")]
    [TestCase(@"cmd /c ""D:\a.bat"" /x", @"D:\a.bat", "/x", "")]
    [TestCase(@"cd ..\tool & a.exe /x > nul 2>&1", @"D:\tool\a.exe", "/x", "")]
    [TestCase(@"pushd \\sv\share && call a.bat ""x > y""", @"\\sv\share\a.bat", "\"x > y\"", "")]
    [TestCase(@"D:\a.exe /p:50%% %1", @"D:\a.exe", "/p:50%% %1", "")]
    [TestCase("D:\\a.exe /x ^\r\n  /y", @"D:\a.exe", "/x /y", "")]
    [TestCase(@"D:\a.exe /in > out.csv", @"D:\a.exe", "/in > out.csv", "")]
    public void いろいろな起動のしかたを読み取る(string text, string path, string args, string workDir)
    {
        var import = Parse(text);
        Assert.That(import.Unread, Is.Empty);
        var step = Only(import);
        Assert.That((step.Path, step.Args, step.WorkDir), Is.EqualTo((path, args, workDir)));
    }

    [TestCase(@"net use X: \\sv\share > nul", "net use", "net", @"use X: \\sv\share", "")]
    [TestCase(@"cd /d D:\work & copy /y a.csv b.csv", "copy", "copy", "/y a.csv b.csv", @"D:\work")]
    [TestCase("robocopy.exe a b\r\nif errorlevel 8 exit /b 1", "robocopy", "robocopy", "a b", "")]
    public void Windowsのコマンドを読み取る(string text, string name, string path, string args, string workDir)
    {
        var import = Parse(text);
        Assert.That(import.Unread, Is.Empty);
        Assert.That(import.Notes, Has.None.Contains("成功とみなしていました"));
        var step = Only(import);
        Assert.That((step.Name, step.Path, step.Args, step.WorkDir), Is.EqualTo((name, path, args, workDir)));
    }

    [TestCase("if exist D:\\x.csv D:\\a.exe")]
    [TestCase("for %%f in (*.csv) do D:\\a.exe %%f")]
    [TestCase("call :sub")]
    [TestCase("findstr a b.csv")]
    [TestCase("%TOOL%\\a.exe")]
    [TestCase("D:\\a.exe | D:\\b.exe")]
    [TestCase("echo 1 > trigger.txt")]
    [TestCase("set /a N=1+1")]
    public void 読み取れない行は元の位置にコメントで残す(string line)
    {
        var import = Parse(@"D:\first.exe", line, @"D:\last.exe");
        Assert.That(import.Unread.Single(), Is.EqualTo("2行目: " + line));
        Assert.That(import.Job.Steps.Select(s => s.Name), Is.EqualTo(["first", Step.UnreadMark + line, "last"]));
        Assert.That(import.Job.Steps[1].IsExe, Is.False);
    }

    [Test]
    public void 失敗時の処理を読み切れなければ止める側に倒す()
    {
        var import = Parse(@"D:\a.exe", "if errorlevel 1 (", @"  D:\tool.exe", ")", @"D:\b.exe");
        Assert.That(import.Job.Steps[0].OnError, Is.EqualTo(OnError.Stop));
        Assert.That(import.Unread.Single(), Does.Contain("tool.exe"));
    }

    [Test]
    public void 飛び先にexeがあれば中断とはみなさない()
    {
        var import = Parse(@"D:\a.exe", "if errorlevel 1 goto NEXT", @"D:\b.exe", ":NEXT", @"D:\c.exe");
        Assert.That(import.Unread.Single(), Does.Contain("goto NEXT"));
    }

    [Test]
    public void Gotoで飛ばす行とサブルーチンは実行する行にしない()
    {
        var import = Parse("goto MAIN", @"D:\skip.exe", ":MAIN", @"D:\a.exe", "exit /b", ":sub", @"D:\sub.exe");
        Assert.That(Only(import).Name, Is.EqualTo("a"));
        Assert.That(import.Unread, Has.Count.EqualTo(2));
    }

    [Test]
    public void 引き継げない環境変数と値の分からない変数を知らせる()
    {
        var import = Parse("set NLS_LANG=Japanese", "set /p KEY=入力", @"D:\a.exe %KEY%");
        Assert.That(import.Notes, Has.Some.Contains("NLS_LANG"));
        Assert.That(import.Notes, Has.Some.Contains("%KEY%"));
    }

    [Test]
    public void 文字コードを見分ける()
    {
        const string text = "rem 処理の説明";
        Assert.That(CmdEncoding.Decode(CmdEncoding.Encoding.GetBytes(text)), Is.EqualTo(text));
        Assert.That(CmdEncoding.Decode(Encoding.UTF8.GetBytes(text)), Is.EqualTo(text));
        Assert.That(CmdEncoding.Decode([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(text)]), Is.EqualTo(text));
    }
}
