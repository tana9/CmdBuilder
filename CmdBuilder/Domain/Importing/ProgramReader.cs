using System.Text.RegularExpressions;

using FilePath = System.IO.Path;

namespace CmdBuilder.Domain.Importing;

/// <summary>exeやバッチを動かす命令を、ステップにする。</summary>
internal sealed partial class ProgramReader(CmdVariables variables, WorkingDirectory directory)
{
    [GeneratedRegex(@"^(?:""(?<p>[^""]+)""|(?<p>[^\s""<>]+))(?<args>.*)$")]
    private static partial Regex Program();

    [GeneratedRegex(@"%date:~0,4%([/_\-]?)%date:~5,2%([/_\-]?)%date:~8,2%", RegexOptions.IgnoreCase)]
    private static partial Regex DateParts();

    /// <returns>実行の命令として読み取れなければ null。Notes は元と動きが変わりうる点。</returns>
    public (Step Step, List<string> Notes)? Read(string text)
    {
        List<string> notes = [];
        if (LaunchCommand.Parse(text, directory, notes) is not { } command) return null;
        if (ShellCommand.Split(command.Text) is { } shell) return (ReadShell(shell.Name, shell.Args, command, notes), notes);
        if (Program().Match(command.Text) is not { Success: true } p) return null;
        if (ReadPath(p.Groups["p"].Value.Trim(), command.Directory, notes) is not { } path) return null;

        var name = FilePath.GetFileNameWithoutExtension(path);
        var step = new Step
        {
            Name = name,
            Path = path,
            Args = ReadArgs(p.Groups["args"].Value, name, notes),
            WorkDir = ReadWorkDir(command, path, notes),
        };
        return (step, notes);
    }

    private Step ReadShell(string name, string text, LaunchCommand command, List<string> notes)
    {
        var args = ReadArgs(text, name, notes);
        // net は動かす場所によらない
        return new Step { Name = ShellCommand.Title(name, args), Path = name, Args = args, WorkDir = ShellCommand.IsNet(name) ? "" : ReadWorkDir(command, "", notes) };
    }

    private static string? ReadPath(string path, string? directory, List<string> notes)
    {
        if (path.StartsWith(':') || CmdVariables.HasReference(path)) return null;
        path = CmdVariables.Unescape(path).Replace('/', '\\');
        var name = path[(path.LastIndexOf('\\') + 1)..];
        if (!name.Contains('.') && name != path && name != "")
        {
            path += ".exe";
            notes.Add($"拡張子のない「{name}」は .exe とみなしました。");
        }
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !WinPath.IsBatch(path)) return null;
        if (WinPath.IsRooted(path)) return path;
        return directory == null ? null : WinPath.Combine(directory, path);
    }

    private string ReadArgs(string text, string name, List<string> notes)
    {
        var args = DateParts().Replace(Redirection.RemoveLogs(text, notes).Trim(), "{yyyy$1MM$2dd}");
        foreach (var v in variables.UnknownIn(args))
            notes.Add($"「{name}」の引数にある {v} は、値を読み取れませんでした。書き直してください。");
        return args;
    }

    /// <returns>exeの場所と同じか、指定がなければ空。</returns>
    private static string ReadWorkDir(LaunchCommand command, string path, List<string> notes)
    {
        if (!command.Moved) return "";
        if (command.Directory is { } dir) return IsSame(dir, WinPath.Directory(path)) ? "" : dir;
        notes.Add("移動先のフォルダーを読み取れず、作業フォルダーが実行ファイルの場所になっている行があります。");
        return "";
    }

    private static bool IsSame(string a, string b)
        => a.TrimEnd('\\').Equals(b.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
}
