namespace CmdBuilder.Domain.Importing;

/// <summary>cd や pushd で移る、今のフォルダー。</summary>
internal sealed class WorkingDirectory(string start)
{
    private readonly Stack<(string? Path, bool Moved)> _stack = new();

    /// <summary>今のフォルダー。分からなくなったら null。</summary>
    public string? Path { get; private set; } = start;

    /// <summary>cd などで明示的に移動したか。</summary>
    public bool Moved { get; private set; }

    /// <summary>移動の命令なら実行する。</summary>
    /// <returns>移動の命令でなければ null。移動先が分からなければ false。</returns>
    public bool? TryRun(string text)
    {
        if (CmdSyntax.IsWord(text, "cd")) return MoveTo(text[2..]);
        if (CmdSyntax.IsWord(text, "chdir")) return MoveTo(text[5..]);
        if (CmdSyntax.IsWord(text, "pushd"))
        {
            _stack.Push((Path, Moved));
            return MoveTo(text[5..]);
        }
        if (CmdSyntax.IsWord(text, "popd"))
        {
            if (_stack.TryPop(out var previous)) (Path, Moved) = previous;
            return true;
        }
        if (text.Length != 2 || text[1] != ':') return null;
        ChangeDrive(text);
        return true;
    }

    private void ChangeDrive(string drive)
    {
        if (Path == null || !Path.StartsWith(drive, StringComparison.OrdinalIgnoreCase)) (Path, Moved) = (drive + "\\", true);
    }

    private bool MoveTo(string argument)
    {
        var dir = argument.Trim();
        if (dir.StartsWith("/d", StringComparison.OrdinalIgnoreCase)) dir = dir[2..].Trim();
        dir = dir.Trim('"');
        if (dir == "") return true;
        Moved = true;
        Path = CmdVariables.HasReference(dir) || (Path == null && !WinPath.IsRooted(dir))
            ? null
            : WinPath.Combine(Path ?? "", CmdVariables.Unescape(dir));
        return Path != null;
    }
}
