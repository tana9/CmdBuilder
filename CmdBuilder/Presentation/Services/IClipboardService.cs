namespace CmdBuilder.Presentation.Services;

public interface IClipboardService
{
    /// <summary>エクスプローラーでコピーしたファイル。無ければ空。</summary>
    IReadOnlyList<string> GetFiles();

    /// <summary>コピーした文字。無ければ空文字。</summary>
    string GetText();

    /// <summary>文字をコピーする。ほかのアプリがクリップボードを使っていれば、何もしない。</summary>
    void SetText(string text);
}
