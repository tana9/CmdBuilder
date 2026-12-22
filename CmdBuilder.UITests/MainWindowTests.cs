using NUnit.Framework.Interfaces;

namespace CmdBuilder.UITests;

/// <summary>
/// 本物の画面を動かし、部品のつなぎ間違いを見つける。細かい動きは CmdBuilder.Tests で確かめる。
/// 画面とキーボードを使うので、ふだんの dotnet test では動かさず、task test:ui で動かす。
/// </summary>
[Explicit("task test:ui で動かす"), Category("UI"), NonParallelizable]
public class MainWindowTests
{
    private string _dir = "";
    private MainWindowDriver _main = null!;

    [SetUp]
    public void Launch()
    {
        _dir = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(PathOf("tool.cmd"), "@exit /b 0\r\n");
        _main = new(PathOf("user"));
    }

    [TearDown]
    public void Close()
    {
        if (_main != null)
        {
            if (TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed) KeepScreenshot();
            _main.Dispose();
        }
        Directory.Delete(_dir, true);
    }

    private void KeepScreenshot()
    {
        var file = Path.Combine(TestContext.CurrentContext.WorkDirectory, TestContext.CurrentContext.Test.MethodName + ".png");
        _main.SaveScreenshot(file);
        TestContext.AddTestAttachment(file);
    }

    private string PathOf(string name) => Path.Combine(_dir, name);

    private string WriteJob()
    {
        var file = PathOf("job.toml");
        File.WriteAllText(file, """
            [[step]]
            name = '処理A'
            path = 'tool.cmd'
            args = '/x'
            test_args = '/t'

            [[step]]
            name = '処理B'
            path = 'tool.cmd'
            args = '/y'
            test_args = '/t'
            """);
        return file;
    }

    private void OpenJob()
    {
        _main.EnterLocation(WriteJob());
        MainWindowDriver.WaitFor(() => _main.Title == "job.toml - CmdBuilder", "設定ファイルが開く");
    }

    [Test]
    public void 設定ファイルの場所を入力して開く()
    {
        OpenJob();
        Assert.That(_main.Rows, Is.EqualTo(["処理A", "処理B"]));

        _main.SelectRow("処理B");
        MainWindowDriver.WaitFor(() => _main.Read("引数(本番)") == "/y", "選んだ行の内容が右側に出る");
        Assert.That(_main.Read("実行ファイル"), Is.EqualTo("tool.cmd"));
    }

    [Test]
    public void 行を追加して保存しcmdを作る()
    {
        _main.ChooseFromMenu("新規");
        MainWindowDriver.WaitFor(() => !_main.Rows.Any(), "一覧が空になる");
        _main.EnterLocation(PathOf("new.toml"));
        MainWindowDriver.WaitFor(() => _main.Title.Contains("new.toml"), "作る場所が決まる");

        _main.Click("行を追加");
        _main.Write("実行ファイル", "tool.cmd");
        _main.Write("名前", "処理C");
        _main.Write("引数(本番)", "/z");
        MainWindowDriver.WaitFor(() => _main.Rows.SequenceEqual(["処理C"]), "一覧に名前が出る");

        _main.Click("保存してcmdを更新");
        MainWindowDriver.WaitFor(() => File.Exists(PathOf("new.cmd")), "cmdができる");
        MainWindowDriver.WaitFor(() => _main.Title == "new.toml - CmdBuilder", "未保存の印が消える");
        Assert.That(File.ReadAllText(PathOf("new.toml")), Does.Contain("処理C"));
        Assert.That(File.ReadAllText(PathOf("new.cmd")), Does.Contain("/z"));
    }

    [Test]
    public void 引数を間違えると問題のタブが出て直すと消える()
    {
        OpenJob();
        Assert.That(_main.IssueTab, Is.Null);

        _main.SelectRow("処理A");
        _main.Write("引数(本番)", "\"閉じ忘れ");
        MainWindowDriver.WaitFor(() => _main.IssueTab == "問題 (エラー 1)", "問題のタブに件数が出る");

        _main.Write("引数(本番)", "\"閉じた\"");
        MainWindowDriver.WaitFor(() => _main.IssueTab == null, "問題のタブが消える");
    }
}
