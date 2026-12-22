using System.Windows.Documents;
using System.Windows.Media;
using System.Xml;

using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using ICSharpCode.AvalonEdit.Rendering;

namespace CmdBuilder.Presentation.Views;

/// <summary>cmdの色分け。単語は Cmd.xshd、色はここで決める。</summary>
public static class CmdHighlighting
{
    public static IHighlightingDefinition Definition { get; } = Load();

    private static IHighlightingDefinition Load()
    {
        using var stream = typeof(CmdHighlighting).Assembly.GetManifestResourceStream("Cmd.xshd")!;
        using var reader = XmlReader.Create(stream);
        var definition = HighlightingLoader.Load(reader, HighlightingManager.Instance);
        Paint("Comment", 0x008000, 0x6A9955);
        Paint("Keyword", 0x0000FF, 0x569CD6);
        Paint("String", 0xA31515, 0xCE9178);
        Paint("Variable", 0x0070A0, 0x9CDCFE);
        Paint("Label", 0x795E26, 0xDCDCAA);
        return definition;

        void Paint(string name, int light, int dark) => definition.GetNamedColor(name).Foreground = new ThemeBrush(light, dark);
    }

    /// <summary>文字の色が明るければダークとみなして色を選ぶ。テーマが変わると描き直される。</summary>
    private sealed class ThemeBrush(int light, int dark) : HighlightingBrush
    {
        private readonly SolidColorBrush _light = Create(light), _dark = Create(dark);

        public override Brush GetBrush(ITextRunConstructionContext context)
        {
            var text = (context?.TextView.GetValue(TextElement.ForegroundProperty) as SolidColorBrush)?.Color ?? Colors.Black;
            return text.R + text.G + text.B > 382 ? _dark : _light;
        }

        private static SolidColorBrush Create(int rgb)
        {
            var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            brush.Freeze();
            return brush;
        }
    }
}
