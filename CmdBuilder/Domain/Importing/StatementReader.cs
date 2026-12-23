using System.Text.RegularExpressions;

using static CmdBuilder.Domain.Importing.CmdSyntax;

namespace CmdBuilder.Domain.Importing;

/// <summary>文を順に見て種類ごとの読み取りに振り分け、結果をまとめる。</summary>
internal sealed partial class StatementReader
{
    private readonly CmdScript _script;
    private readonly CmdVariables _variables;
    private readonly WorkingDirectory _directory;
    private readonly ProgramReader _programs;
    private readonly ImportReport _report;
    private readonly ErrorPolicy _errors = new();
    private Step? _last;       // 直後のエラー判定がかかるステップ
    private bool _exitsZero;

    public StatementReader(CmdScript script, string directory)
    {
        _script = script;
        _variables = new CmdVariables(directory);
        _directory = new WorkingDirectory(directory);
        _programs = new ProgramReader(_variables, _directory);
        _report = new ImportReport();
    }

    // 「D:\a.exe を実行する」のような説明文でなく、止めてある命令とみなせるもの
    [GeneratedRegex(@"^(?:(?:call|start)\s.*|""?(?:[a-z]:|\\\\|%|\.)[^""]*)\.(?:exe|cmd|bat)(?=[""\s]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex DisabledCommand();

    [GeneratedRegex(@"^exit(?:\s+/b)?\s+0$", RegexOptions.IgnoreCase)]
    private static partial Regex ExitZero();

    public CmdImport Read()
    {
        while (_script.Next() is var (text, skipped))
        {
            if (skipped) ReadSkipped(text);
            else ReadStatement(text);
        }
        if (_errors.ContinueUndecided(_report.ActiveSteps, _exitsZero))
            _report.Note("失敗したかを調べていない実行ファイルは、元の動きに合わせて「失敗しても継続」にしました。");
        if (_report.ActiveSteps.Any(s => s.OnError == OnError.Continue))
            _report.Note("継続した実行ファイルに失敗があれば、元のcmdと違い、最後に失敗の終了コードを返します。");
        foreach (var name in _variables.Unused(_script.Lines))
            _report.Note($"環境変数 {name} の設定は引き継がれません。実行ファイルが使っている場合は、別の方法で設定してください。");
        return _report.ToImport();
    }

    // 終わったあとのエラー処理やサブルーチン。ここの命令は順番に実行されるものではない
    private void ReadSkipped(string statement)
    {
        if (statement == "" || IsLabel(statement) || IsComment(statement) || IsQuiet(statement)) return;
        if (!IsWord(statement, "exit") && !IsWord(statement, "goto") && !IsWord(statement, "set")) Unread(statement);
    }

    private void ReadStatement(string statement)
    {
        if (statement == "" || IsLabel(statement)) return;
        if (CommentBody(statement) is { } comment) { ReadComment(comment); return; }

        var text = Expand(statement);
        if (IsWord(text, "if")) ReadIf(statement, text);
        else if (IsWord(text, "for") || text.StartsWith('(')) Unread(statement);
        else ReadCommands(statement, Split(text));
    }

    private void ReadComment(string text)
    {
        text = text.Trim();
        if (DisabledCommand().IsMatch(text) && _programs.Read(Expand(text)) is { } found)
        {
            found.Step.Enabled = false;
            found.Step.Name += "\n元のcmdでコメントになっていた";
            _report.Add(found.Step);
            return;
        }
        text = text.Trim('=', '-', '*', '#', '_', ' ', '　', '\t');
        if (text != "") _report.AddComment(text);
    }

    private void ReadCommands(string statement, List<(string Op, string Text)> parts)
    {
        if (parts.Any(p => p.Op == "|")) { Unread(statement); return; }
        Step? previous = null;
        foreach (var (op, part) in parts)
        {
            if (op == "||") { ReadOtherwise(previous, part); continue; }
            if (op == "&&" && previous != null && !IsQuiet(part))
            {
                _errors.Decide(previous, OnError.Stop);
                _report.Note("「&&」でつないだ実行ファイルは、失敗したら全体を中断する設定にしました。");
            }
            previous = ReadCommand(part, parts.Count == 1 ? statement : part);
        }
    }

    private void ReadOtherwise(Step? previous, string part)
    {
        if (previous != null) { ReadFailure(part); return; }
        // 移動できないときの中断は、生成するcmdが自分で確かめる
        foreach (var c in Commands(part).Where(c => !IsQuiet(c) && !IsStop(c))) Unread(c);
    }

    /// <returns>exeの実行なら、そのステップ。</returns>
    private Step? ReadCommand(string text, string original)
    {
        if (text == "" || IsQuiet(text)) return null;
        if (TryReadState(text) is { } understood)
        {
            if (!understood) Unread(original);
            return null;
        }
        if (_programs.Read(text) is not { } found) { Unread(original); return null; }
        foreach (var n in found.Notes) _report.Note(n);
        _report.Add(found.Step);
        return _last = found.Step;
    }

    /// <summary>流れ、変数、フォルダーを変える命令。</summary>
    /// <returns>そうした命令でなければ null。読み取れなければ false。</returns>
    private bool? TryReadState(string text)
    {
        if (IsWord(text, "exit"))
        {
            _script.End();
            _exitsZero = ExitZero().IsMatch(text);
            return true;
        }
        if (IsWord(text, "goto")) return _script.TryGoTo(LabelName(text));
        if (IsWord(text, "set")) return _variables.TrySet(text);
        return _directory.TryRun(text);
    }

    private void ReadIf(string original, string text)
    {
        if (_last == null || ErrorCheck.Parse(text) is not { } check) { Unread(original); return; }
        var onSuccess = Commands(check.OnSuccess ?? "").Where(c => !IsQuiet(c)).ToList();
        if (check.OnFailure == null && onSuccess.Count > 0) { Unread(original); return; }
        if (check.OnFailure != null)
        {
            if (check.SuccessCodes != "0" && !(ShellCommand.IsRobocopy(_last.Path) && check.SuccessCodes == "0,1,2,3,4,5,6,7"))
                _report.Note($"{_last.Title} は、元のcmdでは終了コード {check.SuccessCodes} を成功とみなしていました。生成するcmdでは、0以外をすべて失敗とみなします。");
            ReadFailure(check.OnFailure);
        }
        foreach (var c in onSuccess) Unread(c);
    }

    private void ReadFailure(string body)
    {
        var commands = Commands(body);
        var rest = commands.Where(c => !IsQuiet(c) && !IsStop(c) && !IsWord(c, "set")).ToList();
        // 失敗時の処理を読み切れないときは、続けるより止めるほうが安全
        _errors.Decide(_last!, commands.Any(IsStop) || rest.Count > 0 ? OnError.Stop : OnError.Continue);
        foreach (var c in rest) Unread(c);
    }

    private bool IsStop(string command)
        => IsWord(command, "exit") || (IsWord(command, "goto") && _script.OnlyEndsAt(LabelName(command)));

    private void Unread(string statement)
    {
        _report.AddUnread(_script.LineNo, statement);
        _variables.Forget(statement);
        if (_last != null && Expand(statement).Contains("errorlevel", StringComparison.OrdinalIgnoreCase))
            _errors.Decide(_last, OnError.Stop);
        _last = null;
    }

    private string Expand(string text) => _variables.Expand(text, _directory.Path);
}
