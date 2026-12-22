using CmdBuilder.Domain.Generation;
using CmdBuilder.Presentation.Views;

using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;

using static CmdBuilder.Tests.Samples;

namespace CmdBuilder.Tests.Presentation;

public class CmdViewerTests
{
    // 「色の名前:文字」を並べたもの
    private static string Colors(string line)
    {
        var document = new TextDocument(line);
        var sections = new DocumentHighlighter(document, CmdHighlighting.Definition).HighlightLine(1).Sections;
        return string.Join(" ", sections.Where(s => s.Color?.Name != null)
            .Select(s => $"{s.Color.Name}:{document.GetText(s.Offset, s.Length)}"));
    }

    [Wpf]
    [TestCase("rem call \"a\" %x%", "Comment:rem call \"a\" %x%")]
    [TestCase("goto :cb_end", "Keyword:goto Label::cb_end")]
    [TestCase(":中断", "Label::中断")]
    [TestCase("call :日付 CB_1日前 || goto :中断", "Keyword:call Label::日付 Keyword:goto Label::中断")]
    [TestCase("exit /b %CB_EXIT%", "Keyword:exit Variable:%CB_EXIT%")]
    [TestCase("set \"A=%~dp0x\"", "Keyword:set String:\"A=%~dp0x\" Variable:%~dp0")]
    [TestCase("echo(!CB_LINE!", "Keyword:echo Variable:!CB_LINE!")]
    [TestCase("D:\\set\\offset.exe", "Keyword:set")]
    public void 行を色分けする(string line, string expected)
    {
        Assert.That(Colors(line), Is.EqualTo(expected));
    }

    [Test, Wpf]
    public void 前の行の引用符が次の行に影響しない()
    {
        var document = new TextDocument("echo \"abc\r\nexit");
        var highlighter = new DocumentHighlighter(document, CmdHighlighting.Definition);
        highlighter.HighlightLine(1);
        Assert.That(highlighter.HighlightLine(2).Sections.Single().Color.Name, Is.EqualTo("Keyword"));
    }

    [Test, Wpf]
    public void 生成したcmdを表示できる()
    {
        var cmd = CmdGenerator.Generate(JobOf(Exe("a")));
        Assert.That(new CmdViewer { Code = cmd }.Text, Is.EqualTo(cmd));
    }
}
