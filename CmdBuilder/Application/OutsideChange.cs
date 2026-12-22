namespace CmdBuilder.Application;

/// <summary>開くか保存したあとに、エディターやほかの人が書き換えた設定ファイル。</summary>
/// <param name="Known">この画面が最後に読み書きした中身。</param>
/// <param name="Text">今の中身。</param>
/// <param name="Content">書き方の違いをそろえたジョブ定義。読み取れなければ null。</param>
/// <param name="Error">読み取れない理由。読み取れたら空。</param>
public sealed record OutsideChange(string File, string Known, string Text, string? Content, string Error);
