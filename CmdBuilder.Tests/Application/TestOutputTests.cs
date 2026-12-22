using CmdBuilder.Application;

namespace CmdBuilder.Tests.Application;

public class TestOutputTests
{
    [Test]
    public void 目印のない行はログになる() => Assert.That(TestOutput.Parse("abc"), Is.EqualTo(new TestOutput("abc", null)));

    [Test]
    public void 目印の行は進み具合になる()
    {
        Assert.That(TestOutput.Parse("##CMDBUILDER## START 2"), Is.EqualTo(new TestOutput(null, new TestStarted(2))));
        Assert.That(TestOutput.Parse("##CMDBUILDER## NG 0 9"), Is.EqualTo(new TestOutput(null, new TestFailed(0, "9"))));
    }

    [Test]
    public void 改行なしの出力に目印が続いても両方を拾う()
        => Assert.That(TestOutput.Parse("done##CMDBUILDER## OK 1 0"), Is.EqualTo(new TestOutput("done", new TestSucceeded(1, "0"))));
}
