using CmdBuilder.Domain;
using CmdBuilder.Infrastructure;

using Xunit;

using static CmdBuilder.Tests.Samples;

namespace CmdBuilder.Tests.Infrastructure;

public class TomlJobStoreTests
{
    private static readonly TomlJobStore Store = new();

    [Fact]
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
        Assert.Equal(toml, Store.ToText(back));
        Assert.Equal((OnError.Continue, OnError.Stop), (back.Steps[1].OnError, back.Steps[2].OnError));
        Assert.Equal((false, "前半の処理\n全体に'動かす'"), (back.Steps[0].IsExe, back.Steps[0].Name));
        Assert.Equal(s.Args, back.Steps[1].Args);
        Assert.Equal((s.Name, "処理B"), (back.Steps[1].Name, back.Steps[2].Name));
        Assert.Equal("", back.Steps[1].TestArgs);
        Assert.Equal("/t", back.Steps[2].TestArgs);
        Assert.Contains(@"path = 'D:\batch\処理A.exe'", toml);
    }

    [Theory]
    [InlineData("nmae = 'x'")]
    [InlineData("version = 2")]
    [InlineData("on_error = 'skip'")]
    [InlineData("[[step]]\ntest_arg = 'x'")]
    [InlineData("[[step]]\nenabled = 'no'")]
    [InlineData("[[step]]\npath = \"C:\\batch\"\nbroken")]
    public void 誤ったTOMLは読み込みを止める(string toml) => Assert.Throws<FormatException>(() => Store.Parse(toml));

    [Fact]
    public void 手で編集しやすい書式で書き出す()
    {
        var s = Exe("処理A", "");
        s.Enabled = false;
        var toml = Store.ToText(JobOf(new Step { Name = "前半の処理\n全体に動かす" }, s));
        var body = string.Join("\r\n", toml.Split("\r\n").Where(l => !l.StartsWith('#')));
        Assert.Equal("""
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

            """.ReplaceLineEndings("\r\n"), body);
    }

    [Fact]
    public void 制御文字や絵文字も失わない()
    {
        var s = Exe("a\0\u001b\t'😀");
        var back = Store.Parse(Store.ToText(JobOf(s))).Steps[0];
        Assert.Equal(s.Name, back.Name);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("success_codes = [0]", "")]
    [InlineData("success_codes = [0, 1]", "a: 0, 1")]
    [InlineData("success_codes = '0, x'", "a: 0, x")]
    public void 以前の成功とみなす終了コードは外したことを伝え保存すると消える(string codes, string dropped)
    {
        var job = Store.Parse($"[[step]]\nname = 'a'\npath = 'a.exe'\n{codes}");
        Assert.Equal(dropped, string.Join("/", job.Dropped));
        var toml = Store.ToText(job);
        Assert.DoesNotContain("success_codes", toml);
        Assert.Empty(Store.Parse(toml).Dropped);
    }

    [Fact]
    public void 以前のジョブ名は読み飛ばし保存すると消える()
    {
        var toml = Store.ToText(Store.Parse("version = 1\nname = '全体'\nlog_dir = 'x'"));
        Assert.Contains("log_dir = 'x'", toml);
        Assert.DoesNotContain("全体", toml);
    }

    [Theory]
    [InlineData("", "", OnError.Stop)] // 手で書いて省略した行は、以前と同じく止める
    [InlineData("", "on_error = 'continue'", OnError.Continue)]
    [InlineData("on_error = 'continue'", "on_error = 'stop'", OnError.Continue)] // ジョブ全体の設定は、各行に移す
    public void 失敗したときの動きを読み取る(string job, string step, OnError expected)
    {
        var read = Store.Parse($"{job}\n[[step]]\nname = '見出し'\n[[step]]\npath = 'a.exe'\n{step}");
        Assert.False(read.Steps[0].IsExe);
        Assert.Equal(expected, read.Steps[1].OnError);
        Assert.Equal(expected, Store.Parse(Store.ToText(read)).Steps[1].OnError);
    }

    [Fact]
    public void 以前の説明と無効にした理由は読み飛ばし保存すると消える()
    {
        var job = Store.Parse("[[step]]\nname = '処理A'\npath = 'a.exe'\ndescription = 'サンプル'\ndisabled_reason = '今は使わない'");
        Assert.Equal("処理A", job.Steps[0].Name);
        var toml = Store.ToText(job);
        Assert.DoesNotContain("サンプル", toml);
        Assert.DoesNotContain("今は使わない", toml);
    }
}
