using System.IO;

using CmdBuilder.Domain;

namespace CmdBuilder.Application;

/// <summary>編集中のジョブ1件。保存先、未保存の変更、元に戻す/やり直しを受け持つ。</summary>
public sealed class JobSession(IJobStore store)
{
    private const string DefaultName = "新しいジョブ";

    private History _history = new("");
    private string _saved = "";
    private string? _importedFrom;
    private string? _fileText; // 最後に読み書きしたときの、ファイルの中身

    /// <summary>保存先。まだ決まっていなければ null。</summary>
    public string? File { get; private set; }

    /// <summary>保存先を決めただけで、まだファイルを作っていないか。</summary>
    public bool IsPlanned { get; private set; }

    public bool IsDirty => _history.Current != _saved;
    public bool CanUndo => _history.CanUndo;
    public bool CanRedo => _history.CanRedo;

    /// <summary>拡張子のない名前。設定ファイル、cmd、ログで共通に使う。まだ保存していなければ、保存先の候補。</summary>
    public string Name => Path.GetFileNameWithoutExtension(File ?? _importedFrom ?? DefaultName);

    /// <summary>保存先を尋ねるときの、最初のフォルダー。決まっていなければ空。</summary>
    public string Folder => FileFolder ?? (_importedFrom == null ? "" : WinPath.Directory(_importedFrom));

    /// <summary>設定ファイルとcmdのあるフォルダー。まだ決まっていなければ null。</summary>
    public string? FileFolder => File == null ? null : WinPath.Directory(File);

    /// <summary>最後に確定した内容の控え。</summary>
    public Draft ToDraft() => new(_history.Current, File, _fileText);

    /// <summary>設定ファイルに保存した。</summary>
    public event Action? Saved;

    /// <summary>最後に確定した内容の写し。</summary>
    public Job Snapshot() => store.Parse(_history.Current);

    public Job New() => Start(new Job(), null);

    /// <exception cref="FormatException">定義の書式が正しくない。</exception>
    public Job Open(string file)
    {
        var text = store.Read(file);
        var job = Start(store.Parse(text), file);
        _fileText = text;
        return job;
    }

    /// <summary>cmdから読み取ったジョブ。まだ保存していないものとして始める。</summary>
    /// <param name="file">読み取ったcmd。</param>
    public Job Import(Job job, string file)
    {
        Start(job, null);
        _importedFrom = file;
        _saved = "";
        return job;
    }

    /// <summary>控えから編集を再開する。まだ保存していないものとして始める。</summary>
    /// <exception cref="FormatException">控えが壊れている。</exception>
    public Job Restore(Draft draft)
    {
        var job = Start(store.Parse(draft.Text), draft.File);
        _saved = "";
        _fileText = draft.FileText;
        return job;
    }

    // ---- ほかでの書き換え ----

    /// <summary>開くか保存したあとに、設定ファイルがほかで書き換えられていないかを調べる。</summary>
    /// <returns>変わっていないか、ファイルが無ければ null。</returns>
    /// <exception cref="IOException">ファイルを読めない。</exception>
    public OutsideChange? FindOutsideChange()
    {
        if (File is not { } file || _fileText is not { } known) return null;
        string text;
        try { text = store.Read(file); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
        if (text == known) return null;
        try { return new(file, known, text, store.ToText(store.Parse(text)), ""); }
        catch (FormatException ex) { return new(file, known, text, null, ex.Message); }
    }

    /// <summary>調べたあとに、保存したり別のファイルを開いたりしていないか。</summary>
    public bool IsCurrent(OutsideChange change) => change.File == File && change.Known == _fileText;

    /// <summary>コメントや書き方だけの違いか、画面と同じ内容になっていて、読み込み直さなくてよいか。</summary>
    public bool HasSameContent(OutsideChange change) => change.Content == _saved || change.Content == _history.Current;

    /// <summary>書き換えられたことを承知して、画面の内容を残す。</summary>
    public void Accept(OutsideChange change) => (_saved, _fileText) = (change.Content ?? "", change.Text);

    /// <summary>書き換えられた内容に合わせる。元に戻せる。</summary>
    public Job Reload(OutsideChange change)
    {
        Accept(change);
        _history.Commit(_saved);
        return Snapshot();
    }

    public void Commit(Job job) => _history.Commit(store.ToText(job));
    public Job? Undo() => _history.Undo() is { } text ? store.Parse(text) : null;
    public Job? Redo() => _history.Redo() is { } text ? store.Parse(text) : null;

    /// <summary>保存先だけを決める。ファイルは、保存するまで作らない。</summary>
    public void Plan(string file)
    {
        if (File != null && !IsPlanned) _saved = ""; // 保存済みのジョブの写しなので、まだ保存していない
        MoveTo(file);
        IsPlanned = true;
        _fileText = null;
    }

    public void Save(string file)
    {
        var job = Snapshot();
        store.Save(job, file);
        _fileText = store.ToText(job);
        MoveTo(file);
        IsPlanned = false;
        _saved = _history.Current;
        Saved?.Invoke();
    }

    private void MoveTo(string file)
    {
        // 前の場所を基準にした相対パスには戻せない
        if (FileFolder is { } folder && folder != WinPath.Directory(file)) _history = new History(_history.Current);
        File = file;
    }

    private Job Start(Job job, string? file)
    {
        IsPlanned = false;
        _importedFrom = null;
        _fileText = null;
        File = file;
        _saved = store.ToText(job);
        _history = new History(_saved);
        return job;
    }
}
