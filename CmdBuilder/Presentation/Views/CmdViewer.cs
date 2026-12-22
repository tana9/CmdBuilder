using System.Windows;
using System.Windows.Media;

using CmdBuilder.Presentation.ViewModels;

using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Rendering;

namespace CmdBuilder.Presentation.Views;

/// <summary>cmdの中身を色分けして見せる。編集はできない。</summary>
public sealed class CmdViewer : TextEditor
{
    public static readonly DependencyProperty CodeProperty = DependencyProperty.Register(
        nameof(Code), typeof(string), typeof(CmdViewer), new PropertyMetadata("", (d, e) => ((CmdViewer)d).Show((string)e.NewValue)));

    public static readonly DependencyProperty MarkedLinesProperty = DependencyProperty.Register(
        nameof(MarkedLines), typeof(CodeLines), typeof(CmdViewer), new PropertyMetadata(null, (d, _) => ((CmdViewer)d).Redraw()));

    public static readonly DependencyProperty MarkBrushProperty = DependencyProperty.Register(
        nameof(MarkBrush), typeof(Brush), typeof(CmdViewer), new PropertyMetadata(null, (d, _) => ((CmdViewer)d).Redraw()));

    public CmdViewer()
    {
        IsReadOnly = true;
        Options.EnableHyperlinks = false;
        Options.EnableEmailHyperlinks = false;
        SyntaxHighlighting = CmdHighlighting.Definition;
        TextArea.TextView.BackgroundRenderers.Add(new MarkedLinesRenderer(this));
    }

    public string Code { get => (string)GetValue(CodeProperty); set => SetValue(CodeProperty, value); }

    /// <summary>目立たせる行。</summary>
    public CodeLines? MarkedLines { get => (CodeLines?)GetValue(MarkedLinesProperty); set => SetValue(MarkedLinesProperty, value); }

    public Brush? MarkBrush { get => (Brush?)GetValue(MarkBrushProperty); set => SetValue(MarkBrushProperty, value); }

    /// <summary>目立たせる行が見える所まで動かす。すべて見えていれば動かさない。</summary>
    public void RevealMarkedLines()
    {
        if (MarkedLines is not { Count: > 0 } marked || marked.First + marked.Count - 1 > Document.LineCount) return;
        var view = TextArea.TextView;
        var top = view.GetVisualTopByDocumentLine(marked.First);
        var bottom = view.GetVisualTopByDocumentLine(marked.First + marked.Count - 1) + view.DefaultLineHeight;
        if (top >= VerticalOffset && bottom <= VerticalOffset + ViewportHeight) return;
        ScrollToVerticalOffset(Math.Max(0, top - view.DefaultLineHeight)); // 前の部分との境目も見せる
    }

    private void Redraw() => TextArea.TextView.InvalidateLayer(KnownLayer.Background);

    private void Show(string? code)
    {
        // 編集のたびに先頭へ戻らないよう、見ていた位置を保つ
        var (x, y) = (HorizontalOffset, VerticalOffset);
        Text = code ?? "";
        ScrollToHorizontalOffset(x);
        ScrollToVerticalOffset(y);
    }
}
