using System.Windows.Threading;

using CmdBuilder.Presentation.Services;

using Xunit;

namespace CmdBuilder.Tests.Presentation;

public class ErrorReporterTests
{
    [Fact]
    public void エラーを記録して知らせ続くようなら終わらせる()
    {
        var log = new FakeErrorLog();
        var dialogs = new FakeDialogs();
        var reporter = new ErrorReporter(log, dialogs);
        Assert.True(reporter.Report(new InvalidOperationException("一")));
        Assert.True(reporter.Report(new InvalidOperationException("二")));
        Assert.False(reporter.Report(new InvalidOperationException("三")));
        Assert.Equal(3, log.Errors.Count);
        Assert.Contains("二", dialogs.Errors[1]);
        Assert.Contains("終了します", dialogs.Errors[2]);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void ほかで受け止めたエラーは知らせない(bool handled, int shown) => Ui.Run(async () =>
    {
        var dialogs = new FakeDialogs();
        var dispatcher = Dispatcher.CurrentDispatcher;
        dispatcher.UnhandledException += (_, e) => e.Handled = handled;
        new ErrorReporter(new FakeErrorLog(), dialogs).Attach(dispatcher, () => { });
        _ = dispatcher.BeginInvoke(() => throw new InvalidOperationException("一"));
        await Dispatcher.Yield(DispatcherPriority.Background);
        Assert.Equal(shown, dialogs.Errors.Count);
    });

    [Fact]
    public void 色の切り替え以外のエラーは見逃さない()
    {
        var error = Assert.Throws<InvalidOperationException>(void () => throw new InvalidOperationException("循環参照"));
        Assert.False(ThemeGuard.IsOverlap(error));
    }
}
