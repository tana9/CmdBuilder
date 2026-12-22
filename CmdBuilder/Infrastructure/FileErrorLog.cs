using System.IO;

using CmdBuilder.Application;

namespace CmdBuilder.Infrastructure;

public sealed class FileErrorLog(string file) : IErrorLog
{
    private const long Limit = 1_000_000;

    public string? Write(Exception error)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            if (File.Exists(file) && new FileInfo(file).Length > Limit) File.Delete(file);
            File.AppendAllText(file, $"[{DateTime.Now:yyyy/MM/dd HH:mm:ss}] {error}\n\n");
            return file;
        }
        catch (Exception ex) when (ex.IsFileError) { return null; }
    }
}
