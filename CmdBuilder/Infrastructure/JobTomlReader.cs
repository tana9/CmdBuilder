using CmdBuilder.Domain;

using Tomlyn;
using Tomlyn.Model;

namespace CmdBuilder.Infrastructure;

/// <summary>TOMLの文字からジョブを読み取る。</summary>
internal static class JobTomlReader
{
    // name は、ジョブ名をファイル名と別に持っていたころの項目。読み飛ばす。
    // on_error は、失敗したときの動きをジョブ全体でも決められたころの項目
    private static readonly HashSet<string> JobKeys = ["version", "name", "log_dir", "on_error", "step"];
    // description と disabled_reason は、名前が1行だけだったころの項目。読み飛ばす。
    // success_codes は、成功とみなす終了コードを選べたころの項目
    private static readonly HashSet<string> StepKeys =
        ["type", "name", "description", "path", "args", "test_args", "work_dir", "success_codes", "on_error", "enabled", "disabled_reason"];

    public static Job Read(string toml)
    {
        var root = Deserialize(toml);
        CheckKeys(root, JobKeys, "ジョブ");
        if (root.TryGetValue("version", out var version) && version is not 1L)
            throw new FormatException($"未対応のversionです: {version}");

        var job = new Job { LogDir = Str(root, "log_dir", "ジョブ") ?? Job.DefaultLogDir };
        var keepGoing = ErrorAction(root, "ジョブ") == OnError.Continue;
        if (!root.TryGetValue("step", out var steps)) return job;
        if (steps is not IEnumerable<TomlTable> tables) throw new FormatException("step は [[step]] の形で書いてください。");

        var no = 0;
        foreach (var t in tables)
        {
            var step = ParseStep(t, $"{++no}番目のstep");
            job.Steps.Add(step);
            if (step.IsExe && SuccessCodes(t) is not "0" and var codes) job.Dropped.Add($"{step.Title}: {codes}");
        }
        if (keepGoing) job.Steps.ForEach(s => s.OnError = OnError.Continue);
        return job;
    }

    private static TomlTable Deserialize(string toml)
    {
        try { return TomlSerializer.Deserialize<TomlTable>(toml) ?? []; }
        catch (TomlException ex) { throw new FormatException("TOMLの書式が正しくありません。\n" + ex.Message, ex); }
    }

    private static Step ParseStep(TomlTable t, string where)
    {
        CheckKeys(t, StepKeys, where);
        // type を書いたコメント行では、ほかの項目を使わない
        if (IsComment(t, where)) return new Step { Name = Name(t, where) };
        return new Step
        {
            Name = Name(t, where),
            Path = Str(t, "path", where) ?? "",
            Args = Str(t, "args", where) ?? "",
            TestArgs = Str(t, "test_args", where) ?? "",
            WorkDir = Str(t, "work_dir", where) ?? "",
            // 画面から保存すると必ず書く。手で書いて省略したものは、以前と同じく止める。名前だけの行はコメントなので、設定しない
            OnError = ErrorAction(t, where) ?? (t.ContainsKey("path") ? OnError.Stop : OnError.Continue),
            Enabled = Bool(t, "enabled", where) ?? true,
        };
    }

    private static string Name(TomlTable t, string where) => (Str(t, "name", where) ?? "").ReplaceLineEndings("\n");

    private static bool IsComment(TomlTable t, string where) => Str(t, "type", where) switch
    {
        null or "exe" => false,
        "comment" => true,
        var x => throw new FormatException($"{where}: typeは 'exe' か 'comment' です: {x}"),
    };

    private static OnError? ErrorAction(TomlTable t, string where) => Str(t, "on_error", where) switch
    {
        null => null,
        "stop" => OnError.Stop,
        "continue" => OnError.Continue,
        var x => throw new FormatException($"{where}: on_errorは 'stop' か 'continue' です: {x}"),
    };

    private static string SuccessCodes(TomlTable t) => (t.TryGetValue("success_codes", out var value) ? value : null) switch
    {
        null => "0",
        TomlArray codes => string.Join(", ", codes),
        var code => $"{code}",
    };

    private static string? Str(TomlTable t, string key, string where)
        => !t.TryGetValue(key, out var v) ? null
            : v as string ?? throw new FormatException($"{where}: {key}は文字列で書いてください。");

    private static bool? Bool(TomlTable t, string key, string where)
        => !t.TryGetValue(key, out var v) ? null
            : v as bool? ?? throw new FormatException($"{where}: {key}は true か false です。");

    // キーの打ち間違いを黙って無視すると、設定したつもりの項目が効かないため止める
    private static void CheckKeys(TomlTable t, HashSet<string> known, string where)
    {
        var unknown = t.Keys.Where(k => !known.Contains(k)).ToList();
        if (unknown.Count > 0) throw new FormatException($"{where}: 知らない項目があります: {string.Join(", ", unknown)}");
    }
}
