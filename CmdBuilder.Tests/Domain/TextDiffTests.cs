using CmdBuilder.Domain;

using Xunit;

namespace CmdBuilder.Tests.Domain;

public class TextDiffTests
{
    private static string Show(string before, string after, int context = 1)
        => string.Join(",", TextDiff.Changes(before, after, context).Select(l => l.Kind switch
        {
            DiffKind.Added => "+" + l.Text,
            DiffKind.Removed => "-" + l.Text,
            _ => l.Text,
        }));

    [Theory]
    [InlineData("a\nb\nc", "a\nb\nc", "")]
    [InlineData("a\r\nb\r\n", "a\nb", "")]
    [InlineData("a\nb\nc\nd\ne", "a\nb\nX\nd\ne", "b,-c,+X,d")]
    [InlineData("a\nb", "a\nb\nc", "b,+c")]
    [InlineData("a\nb\nc", "b\nc", "-a,b")]
    [InlineData("a\n1\n2\n3\nb", "A\n1\n2\n3\nB", "-a,+A,1,...,3,-b,+B")]
    public void 変わった行と前後だけを出す(string before, string after, string expected) => Assert.Equal(expected, Show(before, after));

    [Fact]
    public void 差分をたどると新しい内容になる()
    {
        var random = new Random(1);
        for (var n = 0; n < 500; n++)
        {
            string[] a = Lines(), b = Lines();
            var lines = TextDiff.Changes(string.Join("\n", a), string.Join("\n", b), context: 100);
            if (a.SequenceEqual(b)) { Assert.Empty(lines); continue; }
            Assert.Equal(a, lines.Where(l => l.Kind != DiffKind.Added).Select(l => l.Text));
            Assert.Equal(b, lines.Where(l => l.Kind != DiffKind.Removed).Select(l => l.Text));
        }
        string[] Lines() => [.. Enumerable.Range(0, random.Next(1, 12)).Select(_ => "abc"[random.Next(3)].ToString())];
    }

    [Fact]
    public void とても長くても終わる()
    {
        var before = string.Join("\n", Enumerable.Range(0, 5000));
        var after = string.Join("\n", Enumerable.Range(5000, 5000));
        Assert.Equal(10000, TextDiff.Changes(before, after).Count);
    }
}
