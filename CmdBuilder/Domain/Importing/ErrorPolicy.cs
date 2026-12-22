namespace CmdBuilder.Domain.Importing;

/// <summary>読み取った判定から、各ステップの失敗時の動きを決める。</summary>
internal sealed class ErrorPolicy
{
    private readonly HashSet<Step> _decided = [];

    public void Decide(Step step, OnError onError)
    {
        // 判定が重なったら、止めるほうを採る
        if (_decided.Add(step) || onError == OnError.Stop) step.OnError = onError;
    }

    /// <summary>判定のなかったステップを、元の動きに合わせて「継続」にする。</summary>
    /// <param name="endsWithZero">cmdが最後に必ず0を返すか。</param>
    /// <returns>「継続」にしたものがあれば true。</returns>
    public bool ContinueUndecided(IReadOnlyList<Step> steps, bool endsWithZero)
    {
        // 最後のexeの失敗は、判定がなくてもcmdの終了コードになる
        var undecided = steps.Where(s => !_decided.Contains(s) && (endsWithZero || s != steps[^1])).ToList();
        foreach (var s in steps.Where(s => !_decided.Contains(s))) s.OnError = undecided.Contains(s) ? OnError.Continue : OnError.Stop;
        return undecided.Count > 0;
    }
}
