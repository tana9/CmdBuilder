using System.IO;

using CmdBuilder.Application;
using CmdBuilder.Domain;

namespace CmdBuilder.Infrastructure;

public sealed class CmdFileStore : ICmdFileStore
{
    private const int SharingViolation = 32;

    public string? Read(string file) => File.Exists(file) ? CmdEncoding.Decode(File.ReadAllBytes(file)) : null;

    public bool IsInUse(string file)
    {
        // 同じ名前への変更は何も変えないが、開かれていれば断られる
        try { File.Move(file, file); return false; }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) == SharingViolation) { return true; }
        catch (Exception ex) when (ex.IsFileError) { return false; } // 無いか、権限がない。書くときに分かる
    }

    /// <summary>別名で書いてから置き換える。直接書くと、実行中のcmdの中身が途中で変わってしまう。</summary>
    public void Write(string file, string content)
    {
        var temp = file + ".tmp";
        try
        {
            File.WriteAllBytes(temp, CmdEncoding.Encoding.GetBytes(content));
            File.Move(temp, file, overwrite: true);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    public string Backup(string file, bool keepForever)
    {
        var backup = keepForever ? UnusedName(file) : file + ".bak";
        File.Copy(file, backup, overwrite: !keepForever);
        return backup;
    }

    private static string UnusedName(string file)
    {
        var name = file + ".original.bak";
        for (var i = 2; File.Exists(name); i++) name = $"{file}.original{i}.bak";
        return name;
    }
}
