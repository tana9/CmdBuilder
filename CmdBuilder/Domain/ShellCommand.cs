using System.Text.RegularExpressions;

namespace CmdBuilder.Domain;

/// <summary>「net」や「copy」のように、場所を書かずに名前だけで動かすWindowsのコマンド。</summary>
public static partial class ShellCommand
{
    private static readonly HashSet<string> Names =
    [
        with(StringComparer.OrdinalIgnoreCase),
        // cmd.exeの中の命令
        "copy", "del", "erase", "md", "mkdir", "mklink", "move", "rd", "ren", "rename", "rmdir", "type",
        // Windowsに入っている道具
        "attrib", "cscript", "curl", "icacls", "net", "ping", "powershell", "pwsh", "reg", "robocopy", "sc", "schtasks", "sqlcmd",
        "tar", "taskkill", "timeout", "wscript", "xcopy",
    ];

    // 「del/q a.txt」のように、空白なしで続けて書けるものもある。「tar/x.exe」のような相対パスは含めない
    [GeneratedRegex(@"^(?<name>[a-z]+)(?:\.exe)?(?=\s|/-?[a-z?](?:[\s/:]|$)|$)(?<args>.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Line();

    /// <summary>コマンドの名前か。「net.exe」のように拡張子があれば、cmdと同じ場所にあるファイルとみなす。</summary>
    public static bool IsName(string path) => Names.Contains(path.Trim());

    /// <summary>「net use X: \\server\share」のような1行を、名前と引数に分ける。コマンドでなければ null。</summary>
    public static (string Name, string Args)? Split(string line)
        => Line().Match(line.Trim()) is { Success: true } m && IsName(m.Groups["name"].Value)
            ? (m.Groups["name"].Value, m.Groups["args"].Value.Trim())
            : null;

    /// <summary>行の名前が空のときに入れる名前。net は次の語まで見ないと、何をするか分からない。</summary>
    public static string Title(string name, string args)
        => IsNet(name) && args.Split(' ', 2)[0] is { Length: > 0 } verb && char.IsAsciiLetter(verb[0]) ? $"{name} {verb}" : name;

    public static bool IsNet(string path) => Is(path, "net");

    /// <summary>7以下の終了コードが成功を表すか。</summary>
    public static bool IsRobocopy(string path) => Is(path, "robocopy");

    /// <summary>失敗しても、そのままでは終了コードが0になるか。</summary>
    public static bool HidesFailure(string path) => Is(path, "rd") || Is(path, "rmdir");

    /// <summary>入力を閉じておけるか。timeout は、入力が閉じていると動かない。</summary>
    public static bool AllowsNoInput(string path) => !Is(path, "timeout");

    private static bool Is(string path, string name) => path.Trim().Equals(name, StringComparison.OrdinalIgnoreCase);
}
