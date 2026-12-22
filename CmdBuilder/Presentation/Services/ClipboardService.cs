using System.Runtime.InteropServices;
using System.Windows;

namespace CmdBuilder.Presentation.Services;

public sealed class ClipboardService : IClipboardService
{
    public IReadOnlyList<string> GetFiles()
        => Read(() => Clipboard.ContainsFileDropList() ? Clipboard.GetFileDropList().Cast<string>().ToList() : [], []);

    public string GetText() => Read(Clipboard.GetText, "");

    public void SetText(string text)
    {
        try { Clipboard.SetText(text); }
        catch (ExternalException) { }
    }

    // ほかのアプリがクリップボードを使っている間は開けない
    private static T Read<T>(Func<T> read, T fallback)
    {
        try { return read(); }
        catch (ExternalException) { return fallback; }
    }
}
