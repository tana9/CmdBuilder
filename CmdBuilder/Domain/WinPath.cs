using System.Text.RegularExpressions;

namespace CmdBuilder.Domain;

/// <summary>実行OSに依存しないWindowsパスの処理。</summary>
public static partial class WinPath
{
    // %BIN%、%~dp0、%1 など。「100%」のように、名前に % が付いただけのものは含めない
    [GeneratedRegex(@"%~|^%[\d*]|%[^%\\/]+%")]
    private static partial Regex Variable();

    public static string Directory(string path)
    {
        var i = path.LastIndexOfAny(['\\', '/']);
        if (i < 0) return "";
        // "C:\a.exe" は "C:" ではなく "C:\" を返す
        return i == 2 && path[1] == ':' ? path[..3] : path[..i];
    }

    public static bool IsRooted(string path)
        => path.StartsWith(@"\\") || (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/');

    /// <summary>「D:\a.exe」のように、PCごとに中身の違う場所か。</summary>
    public static bool IsLocal(string path) => IsRooted(path) && !path.StartsWith(@"\\");

    /// <summary>「bin\a.exe」のような相対パスか。変数や「C:a.exe」は、どこを指すか決まらないので含めない。</summary>
    public static bool IsRelative(string path)
        => path != "" && !IsRooted(path) && path[0] is not ('\\' or '/') && !path.Contains(':') && !Variable().IsMatch(path);

    /// <summary>
    /// フォルダーごと別のPCから見ても同じ所を指す相対パス。同じ共有の中か、フォルダーの中になければ null。
    /// 共有の外側や別のドライブは、サーバーとPCで並びが違うかもしれないので相対パスにしない。
    /// </summary>
    public static string? Relative(string folder, string path)
    {
        if (!IsRooted(folder) || !IsRooted(path)) return null;
        var (from, to) = (Parts(folder), Parts(path));
        var shared = from.Zip(to).TakeWhile(x => x.First.Equals(x.Second, StringComparison.OrdinalIgnoreCase)).Count();
        var isShare = folder.StartsWith(@"\\");
        if (isShare != path.StartsWith(@"\\") || shared < (isShare ? 2 : from.Length)) return null; // 2 はサーバー名と共有名
        var relative = string.Join('\\', [.. Enumerable.Repeat("..", from.Length - shared), .. to[shared..]]);
        if (relative == "") return ".";
        return IsRelative(relative) ? relative : null; // 変数と見分けられない名前なら、絶対パスのままにする

        static string[] Parts(string s) => s.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>フォルダーを基準にパスをつなぎ、. と .. を取り除く。</summary>
    public static string Combine(string directory, string path)
    {
        path = path.Replace('/', '\\');
        if (!IsRooted(path))
        {
            var drive = directory.Length >= 2 && directory[1] == ':' ? directory[..2] : "";
            path = path.StartsWith('\\') ? drive + path : directory.TrimEnd('\\') + "\\" + path;
        }
        var root = path.StartsWith(@"\\") ? @"\\" : "";
        var top = root == "" ? 1 : 2; // ドライブか、サーバー名と共有名。ここより上には行けない
        List<string> parts = [];
        foreach (var part in path.Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == "..") { if (parts.Count > top) parts.RemoveAt(parts.Count - 1); }
            else if (part != ".") parts.Add(part);
        }
        var result = root + string.Join('\\', parts);
        return result.Length == 2 && result[1] == ':' ? result + "\\" : result;
    }

    public static bool IsBatch(string path)
        => path.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".bat", StringComparison.OrdinalIgnoreCase);
}
