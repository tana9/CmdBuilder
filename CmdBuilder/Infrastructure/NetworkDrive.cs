using System.Runtime.InteropServices;
using System.Text;

namespace CmdBuilder.Infrastructure;

/// <summary>Z:\ などのネットワークドライブを \\server\share 形式に直す。</summary>
internal static class NetworkDrive
{
    [DllImport("mpr.dll", CharSet = CharSet.Unicode, EntryPoint = "WNetGetConnectionW")]
    private static extern int WNetGetConnection(string localName, StringBuilder remoteName, ref int length);

    /// <summary>UNCパス。ネットワークドライブでなければ null。</summary>
    public static string? ToUnc(string path)
    {
        if (path.Length < 3 || path[1] != ':') return null;
        var buffer = new StringBuilder(1024);
        var length = buffer.Capacity;
        return WNetGetConnection(path[..2], buffer, ref length) == 0 ? buffer + path[2..] : null;
    }
}
