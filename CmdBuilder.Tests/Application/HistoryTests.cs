using CmdBuilder.Application;

using Xunit;

namespace CmdBuilder.Tests.Application;

public class HistoryTests
{
    [Fact]
    public void 元に戻すとやり直し()
    {
        var h = new History("1");
        h.Commit("2");
        h.Commit("2");
        h.Commit("3");
        Assert.Equal("2", h.Undo());
        Assert.Equal("1", h.Undo());
        Assert.Null(h.Undo());
        Assert.Equal("2", h.Redo());
        h.Commit("4");
        Assert.Null(h.Redo());
    }
}
