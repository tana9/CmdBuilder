using CmdBuilder.Domain;

namespace CmdBuilder.Application;

/// <summary>
/// exeの場所を、cmdからの相対パスと絶対パスの間で直す。
/// 共有フォルダーで編集して別のサーバーで動かすときも、cmdとの位置関係で書いてあれば両方で通じる。
/// </summary>
public sealed class PathConverter(IFileSystem files)
{
    /// <summary>cmdと一緒に動かせる場所なら相対パスにする。そうでなければそのまま返す。</summary>
    /// <param name="cmdFolder">cmdのフォルダー。まだ決まっていなければ null。</param>
    public string Shorten(string path, string? cmdFolder)
        => cmdFolder == null ? path : WinPath.Relative(Unc(cmdFolder), Unc(path.Trim())) ?? path;

    /// <summary>相対パスを絶対パスにする。</summary>
    public static string Expand(string path, string cmdFolder)
        => WinPath.IsRelative(path.Trim()) ? WinPath.Combine(cmdFolder, path.Trim()) : path;

    /// <summary>相対パスを、別のPCでも通じる絶対パスにする。cmdがネットワークドライブにあれば \\サーバー\共有 の形にする。</summary>
    public string ExpandToShare(string path, string? cmdFolder) => cmdFolder == null ? path : Expand(path, Unc(cmdFolder));

    /// <summary>cmdの場所が変わっても、同じexeを指すように直す。</summary>
    /// <param name="from">今までの場所。初めて決まるときは null で、相対パスにできるものは相対パスにする。</param>
    public void Relocate(Job job, string? from, string to)
    {
        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) return;
        Convert(job, path => from == null ? Shorten(path, to)
            : WinPath.IsRelative(path.Trim()) ? Shorten(Expand(path, from), to)
            : path); // あえて絶対パスにしてあるものは変えない
    }

    /// <summary>すべてのexeと作業フォルダーの場所を直す。空の欄はそのまま。</summary>
    public static void Convert(Job job, Func<string, string> convert) => Convert(job.Steps, convert);

    public static void Convert(IEnumerable<Step> steps, Func<string, string> convert)
    {
        foreach (var s in steps.Where(s => s.IsExe))
            (s.Path, s.WorkDir) = (s.IsCommand ? s.Path : Apply(s.Path), Apply(s.WorkDir));

        string Apply(string path) => path.Trim() == "" ? path : convert(path);
    }

    /// <summary>cmdを別の場所に書き出して動かしても、元の場所で動かしたときと同じになるようにする。</summary>
    public static void Detach(Job job, string cmdFolder)
    {
        Convert(job, path => Expand(path, cmdFolder));
        foreach (var s in job.Steps.Where(s => s.IsCommand && !ShellCommand.IsNet(s.Path) && s.WorkDir.Trim() == "")) s.WorkDir = cmdFolder;
    }

    private string Unc(string path) => files.ToUnc(path) ?? path;
}
