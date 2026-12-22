using System.IO;

namespace CmdBuilder.Infrastructure;

/// <summary>使う人ごとのファイルを置く場所。</summary>
public static class UserFolder
{
#if DEBUG
    /// <summary>画面を動かすテストが、手元の設定や控えに触れないよう、置く場所を変える環境変数。</summary>
    public const string OverrideVariable = "CMDBUILDER_USER_FOLDER";

    // ふだん使う exe の最近使ったファイルや控えに混ぜない
    private static readonly string Root = Environment.GetEnvironmentVariable(OverrideVariable) ?? InAppData("CmdBuilder.Debug");
#else
    private static readonly string Root = InAppData("CmdBuilder");
#endif

    public static string Settings { get; } = Path.Combine(Root, "settings.json");
    public static string Drafts { get; } = Path.Combine(Root, "drafts");
    public static string ErrorLog { get; } = Path.Combine(Root, "error.log");

    private static string InAppData(string name) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), name);
}
