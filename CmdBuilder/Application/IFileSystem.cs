namespace CmdBuilder.Application;

/// <summary>パスが指すものを調べる。</summary>
public interface IFileSystem
{
    bool FileExists(string path);
    bool DirectoryExists(string path);

    /// <summary>ネットワークドライブのパスをUNCにする。ネットワークドライブでなければ null。</summary>
    string? ToUnc(string path);
}
