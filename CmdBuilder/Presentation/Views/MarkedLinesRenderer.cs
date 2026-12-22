using System.Windows;
using System.Windows.Media;

using ICSharpCode.AvalonEdit.Rendering;

namespace CmdBuilder.Presentation.Views;

/// <summary>目立たせる行の背景に色を付ける。</summary>
internal sealed class MarkedLinesRenderer(CmdViewer viewer) : IBackgroundRenderer
{
    private const double FillOpacity = 0.18;

    public KnownLayer Layer => KnownLayer.Background;

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (viewer is not { MarkedLines: { } marked, MarkBrush: { } brush }) return;
        textView.EnsureVisualLines();
        foreach (var line in textView.VisualLines)
        {
            var no = line.FirstDocumentLine.LineNumber;
            if (no < marked.First || no >= marked.First + marked.Count) continue;
            var top = line.VisualTop - textView.VerticalOffset;
            drawingContext.PushOpacity(FillOpacity);
            drawingContext.DrawRectangle(brush, null, new Rect(0, top, textView.ActualWidth, line.Height));
            drawingContext.Pop();
        }
    }
}
