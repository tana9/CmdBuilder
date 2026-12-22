namespace CmdBuilder.Application;

/// <summary>保存していない編集内容の控え。</summary>
/// <param name="Text">ジョブ定義。</param>
/// <param name="File">編集していた設定ファイル。まだ保存していなければ null。</param>
/// <param name="FileText">最後に読み書きしたときの、設定ファイルの中身。分からなければ null。</param>
public sealed record Draft(string Text, string? File, string? FileText = null);

/// <summary>前回の異常終了で残った控え。</summary>
public sealed record AbandonedDraft(string Id, Draft Draft, DateTime SavedAt);

/// <summary>異常終了に備えて、編集内容を控えておく場所。控えられなくても、本来の作業は止めない。</summary>
public interface IDraftStore
{
    /// <summary>この画面の控えを差し替える。</summary>
    void Save(Draft draft);

    /// <summary>この画面の控えを消す。</summary>
    void Clear();

    /// <summary>もう動いていない画面が残した控え。新しい順。</summary>
    IReadOnlyList<AbandonedDraft> FindAbandoned();
    void Discard(string id);
}
