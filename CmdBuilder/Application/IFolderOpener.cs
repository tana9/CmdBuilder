namespace CmdBuilder.Application;

public interface IFolderOpener
{
    /// <summary>フォルダーをエクスプローラーで開く。</summary>
    void Open(string directory);

    /// <summary>ファイルのあるフォルダーを、そのファイルを選んだ状態で開く。</summary>
    void Select(string file);
}
