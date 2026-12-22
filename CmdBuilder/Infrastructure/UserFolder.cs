using System.IO;

namespace CmdBuilder.Infrastructure;

/// <summary>使う人ごとのファイルを置く場所。</summary>
public static class UserFolder
{
#if DEBUG
    private const string Name = "CmdBuilder.Debug"; // ふだん使う exe の最近使ったファイルや控えに混ぜない
#else
    private const string Name = "CmdBuilder";
#endif
    private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);

    public static string Settings { get; } = Path.Combine(Root, "settings.json");
    public static string Drafts { get; } = Path.Combine(Root, "drafts");
    public static string ErrorLog { get; } = Path.Combine(Root, "error.log");
}
