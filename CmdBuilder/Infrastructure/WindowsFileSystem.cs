using System.IO;

using CmdBuilder.Application;

namespace CmdBuilder.Infrastructure;

public sealed class WindowsFileSystem : IFileSystem
{
    public bool FileExists(string path) => File.Exists(path);
    public bool DirectoryExists(string path) => Directory.Exists(path);
    public string? ToUnc(string path) => NetworkDrive.ToUnc(path);
}
