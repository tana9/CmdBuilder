using System.IO;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>ファイル名から種類を見分ける。</summary>
public static class FileNames
{
    public static bool IsJob(string file) => HasExtension(file, ".toml");
    public static bool IsCmd(string file) => HasExtension(file, ".cmd", ".bat");
    public static bool IsRunnable(string file) => IsCmd(file) || HasExtension(file, ".exe");

    private static bool HasExtension(string file, params string[] extensions)
        => extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase);
}
