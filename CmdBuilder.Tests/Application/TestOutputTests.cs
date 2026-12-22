using CmdBuilder.Application;

using Xunit;

namespace CmdBuilder.Tests.Application;

public class TestOutputTests
{
    [Fact]
    public void 目印のない行はログになる() => Assert.Equal(new TestOutput("abc", null), TestOutput.Parse("abc"));

    [Fact]
    public void 目印の行は進み具合になる()
    {
        Assert.Equal(new TestOutput(null, new TestStarted(2)), TestOutput.Parse("##CMDBUILDER## START 2"));
        Assert.Equal(new TestOutput(null, new TestFailed(0, "9")), TestOutput.Parse("##CMDBUILDER## NG 0 9"));
    }

    [Fact]
    public void 改行なしの出力に目印が続いても両方を拾う()
        => Assert.Equal(new TestOutput("done", new TestSucceeded(1, "0")), TestOutput.Parse("done##CMDBUILDER## OK 1 0"));
}
