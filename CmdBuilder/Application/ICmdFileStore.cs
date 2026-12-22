namespace CmdBuilder.Application;

/// <summary>cmdファイルの読み書き。</summary>
public interface ICmdFileStore
{
    /// <summary>cmdの中身。ファイルが無ければ null。</summary>
    string? Read(string file);

    /// <summary>実行中などで開かれていて、置き換えられないか。</summary>
    bool IsInUse(string file);

    /// <exception cref="IOException">書けないか、使用中。前の中身はそのまま残る。</exception>
    void Write(string file, string content);

    /// <summary>上書きする前に、今のファイルの控えを同じ場所に作る。</summary>
    /// <param name="keepForever">次の控えで上書きされない名前にする。</param>
    /// <returns>控えのファイル。</returns>
    string Backup(string file, bool keepForever);
}
