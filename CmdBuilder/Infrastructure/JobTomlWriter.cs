using CmdBuilder.Domain;

using Tomlyn;
using Tomlyn.Model;

namespace CmdBuilder.Infrastructure;

/// <summary>ジョブをTOMLの文字にする。</summary>
internal static class JobTomlWriter
{
    private const string Header =
        "# CmdBuilder のジョブ定義。[[step]] の並び順がそのまま実行順です。\r\n" +
        "# 手で編集できますが、画面から保存すると「#」のコメントは消えます。\r\n";

    private static readonly TomlSerializerOptions WriteOptions = new()
    {
        NewLine = TomlNewLineKind.CrLf,
        BlankLineBeforeTableHeaders = true,
        // パスの \ をそのまま書けるリテラル文字列を優先する
        StringStylePreferences = new() { PreferLiteralWhenNoEscapes = true },
    };

    public static string Write(Job job)
    {
        var steps = new TomlTableArray();
        foreach (var s in job.Steps) steps.Add(ToTable(s));

        var root = new TomlTable { ["version"] = 1L, ["log_dir"] = job.LogDir };
        if (steps.Count > 0) root["step"] = steps;
        var toml = Header + TomlSerializer.Serialize(root, WriteOptions);
        foreach (var name in job.Steps.Select(s => s.Name).Where(CanSpanLines).Distinct()) toml = SpanLines(toml, name);
        return toml;
    }

    private static TomlTable ToTable(Step s)
    {
        var t = new TomlTable();
        if (!s.IsExe) t["type"] = "comment";
        t["name"] = s.Name;
        if (!s.IsExe) return t;

        t["path"] = s.Path;
        t["args"] = s.Args;
        if (s.TestArgs != "") t["test_args"] = s.TestArgs;
        if (s.WorkDir != "") t["work_dir"] = s.WorkDir;
        t["on_error"] = s.OnError == OnError.Stop ? "stop" : "continue";
        if (!s.Enabled) t["enabled"] = false;
        return t;
    }

    // ''' で囲んだ中では記号を別の書き方に直せないので、そのまま書ける文字だけのときに限る
    private static bool CanSpanLines(string name)
        => name.Contains('\n') && !name.Contains('\'') && !name.Any(c => char.IsControl(c) && c is not ('\n' or '\t'));

    /// <summary>何行もある名前を、\n でつないだ1行でなく、エディターで読める形にする。</summary>
    private static string SpanLines(string toml, string name)
    {
        var line = TomlSerializer.Serialize(new TomlTable { ["name"] = name }, WriteOptions).TrimEnd();
        return toml.Replace($"\r\n{line}\r\n", $"\r\nname = '''\r\n{name.ReplaceLineEndings("\r\n")}'''\r\n");
    }
}
