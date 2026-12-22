using System.Diagnostics;

using CmdBuilder.Application;

namespace CmdBuilder.Infrastructure;

public sealed class ExplorerFolderOpener : IFolderOpener
{
    public void Open(string directory) => Start(new("explorer.exe") { ArgumentList = { directory } });

    // 「/select,」とパスで1つの指定。ArgumentList では全体が " で囲まれ、空白のあるパスを読み取れない
    public void Select(string file) => Start(new("explorer.exe") { Arguments = $"/select,\"{file}\"" });

    private static void Start(ProcessStartInfo info)
    {
        using var process = Process.Start(info);
    }
}
