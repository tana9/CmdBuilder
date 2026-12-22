using CmdBuilder.Domain;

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

    [TestCase("a\nb\nc", "a\nb\nc", "")]
    [TestCase("a\r\nb\r\n", "a\nb", "")]
    [TestCase("a\nb\nc\nd\ne", "a\nb\nX\nd\ne", "b,-c,+X,d")]
    [TestCase("a\nb", "a\nb\nc", "b,+c")]
    [TestCase("a\nb\nc", "b\nc", "-a,b")]
    [TestCase("a\n1\n2\n3\nb", "A\n1\n2\n3\nB", "-a,+A,1,...,3,-b,+B")]
    public void 変わった行と前後だけを出す(string before, string after, string expected) => Assert.That(Show(before, after), Is.EqualTo(expected));

    [Test]
    public void 差分をたどると新しい内容になる()
    {
        var random = new Random(1);
        for (var n = 0; n < 500; n++)
        {
            string[] a = Lines(), b = Lines();
            var lines = TextDiff.Changes(string.Join("\n", a), string.Join("\n", b), context: 100);
            if (a.SequenceEqual(b)) { Assert.That(lines, Is.Empty); continue; }
            Assert.That(lines.Where(l => l.Kind != DiffKind.Added).Select(l => l.Text), Is.EqualTo(a));
            Assert.That(lines.Where(l => l.Kind != DiffKind.Removed).Select(l => l.Text), Is.EqualTo(b));
        }
        string[] Lines() => [.. Enumerable.Range(0, random.Next(1, 12)).Select(_ => "abc"[random.Next(3)].ToString())];
    }

    [Test]
    public void とても長くても終わる()
    {
        var before = string.Join("\n", Enumerable.Range(0, 5000));
        var after = string.Join("\n", Enumerable.Range(5000, 5000));
        Assert.That(TextDiff.Changes(before, after), Has.Count.EqualTo(10000));
    }
}
