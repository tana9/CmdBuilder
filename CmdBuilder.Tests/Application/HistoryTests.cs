using CmdBuilder.Application;

namespace CmdBuilder.Tests.Application;

public class HistoryTests
{
    [Test]
    public void 元に戻すとやり直し()
    {
        var h = new History("1");
        h.Commit("2");
        h.Commit("2");
        h.Commit("3");
        Assert.That(h.Undo(), Is.EqualTo("2"));
        Assert.That(h.Undo(), Is.EqualTo("1"));
        Assert.That(h.Undo(), Is.Null);
        Assert.That(h.Redo(), Is.EqualTo("2"));
        h.Commit("4");
        Assert.That(h.Redo(), Is.Null);
    }
}
