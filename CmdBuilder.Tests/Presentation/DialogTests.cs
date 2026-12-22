using CmdBuilder.Domain;
using CmdBuilder.Presentation.Dialogs;

using Xunit;

namespace CmdBuilder.Tests.Presentation;

public class DialogTests
{
    [Fact]
    public void 押したボタンを答えにして閉じる()
    {
        var clipboard = new FakeClipboard();
        var vm = new MessageViewModel("続けますか?", MessageKind.Warning, 1, ["はい", "いいえ"], clipboard);
        var closed = 0;
        vm.CloseRequested += (_, _) => closed++;
        Assert.Equal([(false, false), (true, true)], vm.Choices.Select(c => (c.IsDefault, c.IsCancel)));
        Assert.Equal(-1, vm.Answer); // 押さずに閉じたとき

        vm.CopyCommand.Execute(null);
        Assert.Equal(("続けますか?", 0), (clipboard.Text, closed));
        vm.Choices[0].Command.Execute(null);
        Assert.Equal((0, 1), (vm.Answer, closed));
    }

    [Theory]
    [InlineData(false, "更新する")]
    [InlineData(true, "キャンセル")] // うっかり進まないように
    public void 更新の確認で最初に選ぶボタンは注意の有無で変える(bool careful, string expected)
    {
        var vm = new UpdateViewModel("", [], [new(DiffKind.Added, "a"), new(DiffKind.Removed, "b"), new(DiffKind.Added, "c")], careful);
        Assert.Equal(expected, vm.Choices.Single(c => c.IsDefault).Text);
        Assert.Equal(("増える行 2・消える行 1", false, true), (vm.Summary, vm.HasWarnings, vm.HasChanges));
        Assert.False(vm.IsAccepted);
        vm.Choices[0].Command.Execute(null);
        Assert.True(vm.IsAccepted);
    }

    [Fact]
    public void ログの出力先を選ぶか初期値に戻せる()
    {
        string? answer = null;
        var vm = new LogDirViewModel(@"E:\old", @"D:\作業", _ => answer);
        vm.BrowseCommand.Execute(null); // 選ぶのをやめた
        Assert.Equal(@"E:\old", vm.LogDir);
        answer = @"D:\作業\log";
        vm.BrowseCommand.Execute(null);
        Assert.Equal("log", vm.LogDir);
        vm.Input = " \"E:\\logs\" ";
        Assert.Equal(@"E:\logs", vm.LogDir);
        vm.ResetCommand.Execute(null);
        Assert.Equal(("logs", false), (vm.LogDir, vm.IsAccepted));
        vm.AcceptCommand.Execute(null);
        Assert.True(vm.IsAccepted);
    }

    [Theory]
    [InlineData(@"D:\作業\log", @"D:\作業", "log")]
    [InlineData(@"D:\作業", @"D:\作業", ".")]
    [InlineData(@"D:\logs", @"D:\作業", @"D:\logs")]
    [InlineData(@"E:\logs", @"D:\作業", @"E:\logs")]
    [InlineData(@"D:\logs", null, @"D:\logs")]
    public void 選んだログのフォルダーはcmdのフォルダーの中なら相対パスにする(string folder, string? cmdFolder, string expected)
        => Assert.Equal(expected, LogDirViewModel.Shorten(folder, cmdFolder));
}
