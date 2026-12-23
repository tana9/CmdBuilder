namespace CmdBuilder.Domain;

/// <summary>Error は直すまで進めない。</summary>
public enum Severity { Error, Warning }

/// <summary>問題のある項目。どれとも言えなければ Other。</summary>
public enum StepField { Other, Path, Args, TestArgs, WorkDir }

public sealed record Issue(Severity Severity, Step? Step, string Message, StepField Field = StepField.Other)
{
    public string Text => $"{(Severity == Severity.Error ? "エラー" : "注意")}  {(Step == null ? "" : $"{Step.Title}: ")}{Message}";

    /// <summary>テストだけに関わり、本番のcmdには影響しない。</summary>
    public bool IsTestOnly => Field == StepField.TestArgs && Severity != Severity.Error;

    /// <summary>このPCから見つからないだけの注意。別のサーバーで動かすcmdでは、いつも出る。</summary>
    public bool IsMissing => Severity == Severity.Warning && Field is (StepField.Path or StepField.WorkDir);
}

/// <summary>
/// cmdを作る前、テストする前に見つけられる問題を調べる。
/// 実行ファイルが見つからなければエラーにする。ただし D:\ のような場所はPCごとに違い、
/// 別のサーバーにだけあるのかもしれないので「注意」にとどめる。
/// </summary>
public static class JobChecker
{
    /// <param name="targets">調べるステップ。null なら有効なステップすべて。</param>
    /// <param name="cmdFolder">相対パスの基準。まだ保存していなければ null。</param>
    public static List<Issue> Check(Job job, IReadOnlyCollection<Step>? targets, string? cmdFolder,
        Func<string, bool> fileExists, Func<string, bool> dirExists)
    {
        List<Issue> issues = [];
        if (!CmdEncoding.CanEncode(job.LogDir))
            issues.Add(new(Severity.Error, null, "ログの出力先に、Shift_JISで表せない文字があります"));
        if (!IsLogDir(job.LogDir.Trim()))
            issues.Add(new(Severity.Error, null, @"ログの出力先は、C:\ や \\ で始まる絶対パスか、logs のような相対パスで指定してください。変数や "" < > | は使えません"));

        foreach (var s in job.Steps)
        {
            var checker = new StepChecker(s, issues, cmdFolder, fileExists, dirExists);
            checker.CheckCharacters();
            if (s.IsUnread) checker.WarnUnread();
            if (!s.IsExe || !(targets?.Contains(s) ?? s.Enabled)) continue;
            checker.CheckExecution();
            if (targets != null) checker.CheckCommandFolder();
        }
        return issues;
    }

    // 空なら、cmdと同じ場所
    private static bool IsLogDir(string dir)
        => dir == "" || ((WinPath.IsRooted(dir) || WinPath.IsRelative(dir)) && dir.IndexOfAny(['"', '<', '>', '|']) < 0);

    private sealed class StepChecker(Step s, List<Issue> issues, string? cmdFolder, Func<string, bool> fileExists, Func<string, bool> dirExists)
    {
        public void CheckCharacters()
        {
            if (!CmdEncoding.CanEncode(s.Name + s.Path + s.Args + s.TestArgs + s.WorkDir))
                Error("Shift_JISで表せない文字があります");
        }

        public void WarnUnread() => Warn("元のcmdから読み取れなかった行です。このままでは実行されません");

        public void CheckExecution()
        {
            if (s.IsBlank)
            {
                Error("名前か実行ファイルを入力してください", StepField.Path);
                return;
            }
            CheckPath(s.Path.Trim());
            CheckWorkDir(s.WorkDir.Trim());
            CheckArgs(s.Args, "引数", StepField.Args);
            CheckArgs(s.TestArgs, "テスト引数", StepField.TestArgs);
            // どちらも空なのは普通なので、テストの前にだけ知らせる
            if (s.TestArgs.Trim() != "" && s.TestArgs.Trim() == s.Args.Trim()) Warn("テスト引数が本番と同じです", StepField.TestArgs);
        }

        /// <summary>保存する前に動かすと一時フォルダーで動き、del などが思わぬファイルに効いてしまう。</summary>
        public void CheckCommandFolder()
        {
            if (s.IsCommand && !ShellCommand.IsNet(s.Path) && s.WorkDir.Trim() == "" && cmdFolder == null)
                Error("作業フォルダーが空のコマンドは、cmdの場所で動きます。先に設定ファイルを保存するか、作業フォルダーを指定してください", StepField.WorkDir);
        }

        private void CheckPath(string path)
        {
            if (s.IsCommand) return;
            if (ShellCommand.Split(path) is { Args: not "" } command)
            {
                Error($"「{command.Name}」より後ろは、引数の欄に書いてください", StepField.Path);
                return;
            }
            if (path == "") Error("実行ファイルが未指定です", StepField.Path);
            else if (Locate(path, "実行ファイル", StepField.Path) is { } full && !fileExists(full))
            {
                if (WinPath.IsLocal(path)) Warn("実行ファイルがこのPCから見つかりません", StepField.Path);
                else Error("実行ファイルが見つかりません", StepField.Path);
            }
        }

        private void CheckWorkDir(string dir)
        {
            if (dir != "" && Locate(dir, "作業フォルダー", StepField.WorkDir) is { } full && !dirExists(full))
                Warn("作業フォルダーがこのPCから見つかりません", StepField.WorkDir);
        }

        /// <returns>このPCで見る場所。決まらなければエラーを足して null。</returns>
        private string? Locate(string path, string label, StepField field)
        {
            if (WinPath.IsRooted(path)) return path;
            if (!WinPath.IsRelative(path)) Error($@"{label}は、C:\ や \\ で始まる絶対パスか、bin\a.exe のような相対パスで指定してください", field);
            else if (cmdFolder == null) Error($"{label}の相対パスは、cmdの場所が基準です。先に設定ファイルを保存するか、絶対パスで指定してください", field);
            else return WinPath.Combine(cmdFolder, path);
            return null;
        }

        private void CheckArgs(string args, string label, StepField field)
        {
            bool quoted = false, special = false, escaped = false;
            foreach (var (previous, c) in args.Prepend(' ').Zip(args))
            {
                if (c == '"') quoted = !quoted;
                else if (!quoted && "&|<>^".Contains(c)) special = true;
                if (!quoted && previous == '^' && "&|<>".Contains(c)) escaped = true;
            }
            if (quoted) Error($"{label}の \" が閉じていません", field);
            if (escaped && WinPath.IsBatch(s.Path.Trim())) Error($"{label}に ^& や ^| があると、バッチは実行されません。文字として渡すなら \" で囲んでください", field);
            else if (special) Warn($"{label}に & | < > ^ があります。文字として渡すなら \" で囲んでください", field);
        }

        private void Error(string message, StepField field = StepField.Other) => issues.Add(new(Severity.Error, s, message, field));
        private void Warn(string message, StepField field = StepField.Other) => issues.Add(new(Severity.Warning, s, message, field));
    }
}
