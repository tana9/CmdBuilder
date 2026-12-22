using System.Windows.Threading;

using CmdBuilder.Presentation.Services;

namespace CmdBuilder.Tests.Presentation;

public class ErrorReporterTests
{
    [Test]
    public void エラーを記録して知らせ続くようなら終わらせる()
    {
        var log = new FakeErrorLog();
        var dialogs = new FakeDialogs();
        var reporter = new ErrorReporter(log, dialogs);
        Assert.That(reporter.Report(new InvalidOperationException("一")), Is.True);
        Assert.That(reporter.Report(new InvalidOperationException("二")), Is.True);
        Assert.That(reporter.Report(new InvalidOperationException("三")), Is.False);
        Assert.That(log.Errors, Has.Count.EqualTo(3));
        Assert.That(dialogs.Errors[1], Does.Contain("二"));
        Assert.That(dialogs.Errors[2], Does.Contain("終了します"));
    }

    [Wpf]
    [TestCase(true, 0)]
    [TestCase(false, 1)]
    public void ほかで受け止めたエラーは知らせない(bool handled, int shown)
    {
        var dialogs = new FakeDialogs();
        var dispatcher = Dispatcher.CurrentDispatcher;
        dispatcher.UnhandledException += (_, e) => e.Handled = handled;
        new ErrorReporter(new FakeErrorLog(), dialogs).Attach(dispatcher, () => { });
        _ = dispatcher.BeginInvoke(() => throw new InvalidOperationException("一"));
        dispatcher.Invoke(() => { }, DispatcherPriority.Background); // 上の処理が動くまで待つ
        Assert.That(dialogs.Errors, Has.Count.EqualTo(shown));
    }

    [Test]
    public void 色の切り替え以外のエラーは見逃さない()
    {
        var error = Assert.Throws<InvalidOperationException>(void () => throw new InvalidOperationException("循環参照"));
        Assert.That(ThemeGuard.IsOverlap(error), Is.False);
    }
}
