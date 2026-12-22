namespace CmdBuilder.Domain.Importing;

/// <summary>読み取った結果をためる。</summary>
internal sealed class ImportReport
{
    private readonly Job _job = new();
    private readonly List<string> _unread = [];
    private readonly List<string> _notes = [];

    public IReadOnlyList<Step> ActiveSteps => [.. _job.Steps.Where(s => s.IsExe && s.Enabled)];

    public void Add(Step step) => _job.Steps.Add(step);
    public void AddComment(string text) => Add(new Step { Name = text });

    public void AddUnread(int lineNo, string statement)
    {
        foreach (var line in statement.Split('\n').Where(l => l.Trim('(', ')', ' ') != ""))
        {
            _unread.Add($"{lineNo}行目: {line}");
            AddComment(Step.UnreadMark + line);
        }
    }

    public void Note(string text)
    {
        if (!_notes.Contains(text)) _notes.Add(text);
    }

    public CmdImport ToImport() => new(_job, _unread, _notes);
}
