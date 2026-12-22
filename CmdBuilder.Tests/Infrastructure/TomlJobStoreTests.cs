using CmdBuilder.Domain;
using CmdBuilder.Infrastructure;

using static CmdBuilder.Tests.Samples;

namespace CmdBuilder.Tests.Infrastructure;

public class TomlJobStoreTests
{
    private static readonly TomlJobStore Store = new();

    [Test]
    public void TOMLに保存して読み直しても同じ内容になる()
    {
        var s = Exe("処理A", "");
        s.Args = "/name:\"it's 100%\" \\\\sv\\表示\\";
        s.WorkDir = @"C:\work";
        s.OnError = OnError.Continue;
        s.Enabled = false;
        s.Name = "処理A\n補足1\n補足2";
        var job = JobOf(new Step { Name = "前半の処理\n全体に'動かす'" }, s, Exe("処理B", "/t"));
        var toml = Store.ToText(job);
        var back = Store.Parse(toml);
        Assert.That(Store.ToText(back), Is.EqualTo(toml));
        Assert.That((back.Steps[1].OnError, back.Steps[2].OnError), Is.EqualTo((OnError.Continue, OnError.Stop)));
        Assert.That((back.Steps[0].IsExe, back.Steps[0].Name), Is.EqualTo((false, "前半の処理\n全体に'動かす'")));
        Assert.That(back.Steps[1].Args, Is.EqualTo(s.Args));
        Assert.That((back.Steps[1].Name, back.Steps[2].Name), Is.EqualTo((s.Name, "処理B")));
        Assert.That(back.Steps[1].TestArgs, Is.EqualTo(""));
        Assert.That(back.Steps[2].TestArgs, Is.EqualTo("/t"));
        Assert.That(toml, Does.Contain(@"path = 'D:\batch\処理A.exe'"));
    }

    [TestCase("nmae = 'x'")]
    [TestCase("version = 2")]
    [TestCase("on_error = 'skip'")]
    [TestCase("[[step]]\ntest_arg = 'x'")]
    [TestCase("[[step]]\nenabled = 'no'")]
    [TestCase("[[step]]\npath = \"C:\\batch\"\nbroken")]
    public void 誤ったTOMLは読み込みを止める(string toml) => Assert.Throws<FormatException>(() => Store.Parse(toml));

    [Test]
    public void 手で編集しやすい書式で書き出す()
    {
        var s = Exe("処理A", "");
        s.Enabled = false;
        var toml = Store.ToText(JobOf(new Step { Name = "前半の処理\n全体に動かす" }, s));
        var body = string.Join("\r\n", toml.Split("\r\n").Where(l => !l.StartsWith('#')));
        Assert.That(body, Is.EqualTo("""
            version = 1
            log_dir = 'logs'

            [[step]]
            type = 'comment'
            name = '''
            前半の処理
            全体に動かす'''

            [[step]]
            name = '処理A'
            path = 'D:\batch\処理A.exe'
            args = '/p'
            on_error = 'stop'
            enabled = false

            """.ReplaceLineEndings("\r\n")));
    }

    [Test]
    public void 制御文字や絵文字も失わない()
    {
        var s = Exe("a\0\u001b\t'😀");
        var back = Store.Parse(Store.ToText(JobOf(s))).Steps[0];
        Assert.That(back.Name, Is.EqualTo(s.Name));
    }

    [TestCase("", "")]
    [TestCase("success_codes = [0]", "")]
    [TestCase("success_codes = [0, 1]", "a: 0, 1")]
    [TestCase("success_codes = '0, x'", "a: 0, x")]
    public void 以前の成功とみなす終了コードは外したことを伝え保存すると消える(string codes, string dropped)
    {
        var job = Store.Parse($"[[step]]\nname = 'a'\npath = 'a.exe'\n{codes}");
        Assert.That(string.Join("/", job.Dropped), Is.EqualTo(dropped));
        var toml = Store.ToText(job);
        Assert.That(toml, Does.Not.Contain("success_codes"));
        Assert.That(Store.Parse(toml).Dropped, Is.Empty);
    }

    [Test]
    public void 以前のジョブ名は読み飛ばし保存すると消える()
    {
        var toml = Store.ToText(Store.Parse("version = 1\nname = '全体'\nlog_dir = 'x'"));
        Assert.That(toml, Does.Contain("log_dir = 'x'"));
        Assert.That(toml, Does.Not.Contain("全体"));
    }

    [TestCase("", "", OnError.Stop)] // 手で書いて省略した行は、以前と同じく止める
    [TestCase("", "on_error = 'continue'", OnError.Continue)]
    [TestCase("on_error = 'continue'", "on_error = 'stop'", OnError.Continue)] // ジョブ全体の設定は、各行に移す
    public void 失敗したときの動きを読み取る(string job, string step, OnError expected)
    {
        var read = Store.Parse($"{job}\n[[step]]\nname = '見出し'\n[[step]]\npath = 'a.exe'\n{step}");
        Assert.That(read.Steps[0].IsExe, Is.False);
        Assert.That(read.Steps[1].OnError, Is.EqualTo(expected));
        Assert.That(Store.Parse(Store.ToText(read)).Steps[1].OnError, Is.EqualTo(expected));
    }

    [Test]
    public void 以前の説明と無効にした理由は読み飛ばし保存すると消える()
    {
        var job = Store.Parse("[[step]]\nname = '処理A'\npath = 'a.exe'\ndescription = 'サンプル'\ndisabled_reason = '今は使わない'");
        Assert.That(job.Steps[0].Name, Is.EqualTo("処理A"));
        var toml = Store.ToText(job);
        Assert.That(toml, Does.Not.Contain("サンプル"));
        Assert.That(toml, Does.Not.Contain("今は使わない"));
    }
}
