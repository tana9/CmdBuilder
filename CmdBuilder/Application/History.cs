namespace CmdBuilder.Application;

/// <summary>ジョブ全体をTOML文字列で覚える「元に戻す/やり直し」。</summary>
public sealed class History(string initial)
{
    private readonly Stack<string> _undo = new(), _redo = new();

    public string Current { get; private set; } = initial;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    public void Commit(string state)
    {
        if (state == Current) return;
        _undo.Push(Current);
        _redo.Clear();
        Current = state;
    }

    public string? Undo() => Move(_undo, _redo);
    public string? Redo() => Move(_redo, _undo);

    private string? Move(Stack<string> from, Stack<string> to)
    {
        if (from.Count == 0) return null;
        to.Push(Current);
        return Current = from.Pop();
    }
}
