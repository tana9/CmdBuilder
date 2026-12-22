using CmdBuilder.Domain;
using CmdBuilder.Presentation.Dialogs;

namespace CmdBuilder.Tests.Presentation;

public class DialogTests
{
    [Test]
    public void 押したボタンを答えにして閉じる()
    {
        var clipboard = new FakeClipboard();
        var vm = new MessageViewModel("続けますか?", MessageKind.Warning, 1, ["はい", "いいえ"], clipboard);
        var closed = 0;
        vm.CloseRequested += (_, _) => closed++;
        Assert.That(vm.Choices.Select(c => (c.IsDefault, c.IsCancel)), Is.EqualTo([(false, false), (true, true)]));
        Assert.That(vm.Answer, Is.EqualTo(-1)); // 押さずに閉じたとき

        vm.CopyCommand.Execute(null);
        Assert.That((clipboard.Text, closed), Is.EqualTo(("続けますか?", 0)));
        vm.Choices[0].Command.Execute(null);
        Assert.That((vm.Answer, closed), Is.EqualTo((0, 1)));
    }

    [TestCase(false, "更新する")]
    [TestCase(true, "キャンセル")] // うっかり進まないように
    public void 更新の確認で最初に選ぶボタンは注意の有無で変える(bool careful, string expected)
    {
        var vm = new UpdateViewModel("", [], [new(DiffKind.Added, "a"), new(DiffKind.Removed, "b"), new(DiffKind.Added, "c")], careful);
        Assert.That(vm.Choices.Single(c => c.IsDefault).Text, Is.EqualTo(expected));
        Assert.That((vm.Summary, vm.HasWarnings, vm.HasChanges), Is.EqualTo(("増える行 2・消える行 1", false, true)));
        Assert.That(vm.IsAccepted, Is.False);
        vm.Choices[0].Command.Execute(null);
        Assert.That(vm.IsAccepted, Is.True);
    }

    [Test]
    public void ログの出力先を選ぶか初期値に戻せる()
    {
        string? answer = null;
        var vm = new LogDirViewModel(@"E:\old", @"D:\作業", _ => answer);
        vm.BrowseCommand.Execute(null); // 選ぶのをやめた
        Assert.That(vm.LogDir, Is.EqualTo(@"E:\old"));
        answer = @"D:\作業\log";
        vm.BrowseCommand.Execute(null);
        Assert.That(vm.LogDir, Is.EqualTo("log"));
        vm.Input = " \"E:\\logs\" ";
        Assert.That(vm.LogDir, Is.EqualTo(@"E:\logs"));
        vm.ResetCommand.Execute(null);
        Assert.That((vm.LogDir, vm.IsAccepted), Is.EqualTo(("logs", false)));
        vm.AcceptCommand.Execute(null);
        Assert.That(vm.IsAccepted, Is.True);
    }

    [TestCase(@"D:\作業\log", @"D:\作業", "log")]
    [TestCase(@"D:\作業", @"D:\作業", ".")]
    [TestCase(@"D:\logs", @"D:\作業", @"D:\logs")]
    [TestCase(@"E:\logs", @"D:\作業", @"E:\logs")]
    [TestCase(@"D:\logs", null, @"D:\logs")]
    public void 選んだログのフォルダーはcmdのフォルダーの中なら相対パスにする(string folder, string? cmdFolder, string expected)
        => Assert.That(LogDirViewModel.Shorten(folder, cmdFolder), Is.EqualTo(expected));
}
