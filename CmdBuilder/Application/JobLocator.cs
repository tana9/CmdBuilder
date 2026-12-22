using System.IO;

using CmdBuilder.Domain.Generation;

namespace CmdBuilder.Application;

/// <summary>cmdから、対になる設定ファイルを探す。</summary>
public sealed class JobLocator(ICmdFileStore cmdFiles, IFileSystem files)
{
    /// <returns>同じ場所にある同じ名前の設定ファイル。無ければ null。</returns>
    public string? Find(string cmd)
    {
        var job = Path.ChangeExtension(cmd, ".toml");
        return files.FileExists(job) ? job : null;
    }

    /// <summary>設定ファイルから作ったcmdのときだけ探す。手書きのcmdは、設定ファイルと中身が違うかもしれない。</summary>
    public string? FindSource(string cmd) => IsGenerated(cmd) ? Find(cmd) : null;

    private bool IsGenerated(string cmd)
    {
        try { return cmdFiles.Read(cmd) is { } content && CmdGenerator.IsGenerated(content); }
        catch (Exception ex) when (ex.IsFileError) { return false; }
    }
}
