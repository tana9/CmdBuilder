using CmdBuilder.Domain.Generation;
using CmdBuilder.Presentation.Views;

using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;

using Xunit;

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

    [Theory]
    [InlineData("rem call \"a\" %x%", "Comment:rem call \"a\" %x%")]
    [InlineData("goto :cb_end", "Keyword:goto Label::cb_end")]
    [InlineData(":中断", "Label::中断")]
    [InlineData("call :日付 CB_1日前 || goto :中断", "Keyword:call Label::日付 Keyword:goto Label::中断")]
    [InlineData("exit /b %CB_EXIT%", "Keyword:exit Variable:%CB_EXIT%")]
    [InlineData("set \"A=%~dp0x\"", "Keyword:set String:\"A=%~dp0x\" Variable:%~dp0")]
    [InlineData("echo(!CB_LINE!", "Keyword:echo Variable:!CB_LINE!")]
    [InlineData("D:\\set\\offset.exe", "Keyword:set")]
    public void 行を色分けする(string line, string expected) => Ui.Run(() =>
    {
        Assert.Equal(expected, Colors(line));
        return Task.CompletedTask;
    });

    [Fact]
    public void 前の行の引用符が次の行に影響しない() => Ui.Run(() =>
    {
        var document = new TextDocument("echo \"abc\r\nexit");
        var highlighter = new DocumentHighlighter(document, CmdHighlighting.Definition);
        highlighter.HighlightLine(1);
        Assert.Equal("Keyword", Assert.Single(highlighter.HighlightLine(2).Sections).Color.Name);
        return Task.CompletedTask;
    });

    [Fact]
    public void 生成したcmdを表示できる() => Ui.Run(() =>
    {
        var cmd = CmdGenerator.Generate(JobOf(Exe("a")));
        Assert.Equal(cmd, new CmdViewer { Code = cmd }.Text);
        return Task.CompletedTask;
    });
}
