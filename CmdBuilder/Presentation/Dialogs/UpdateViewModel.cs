using CmdBuilder.Domain;

namespace CmdBuilder.Presentation.Dialogs;

/// <param name="changes">変わる行。新しく作るので比べるものがなければ空。</param>
/// <param name="careful">うっかり進まないよう、最初は取り消す側を選んでおく。</param>
public sealed class UpdateViewModel(string message, IReadOnlyList<string> warnings, IReadOnlyList<DiffLine> changes, bool careful)
    : ChoiceViewModel(message, careful ? 1 : 0, ["更新する", "キャンセル"])
{
    public IReadOnlyList<string> Warnings { get; } = warnings;
    public IReadOnlyList<DiffLine> Changes { get; } = changes;
    public string Summary { get; } = $"増える行 {changes.Count(c => c.Kind == DiffKind.Added)}・消える行 {changes.Count(c => c.Kind == DiffKind.Removed)}";
    public bool HasWarnings => Warnings.Count > 0;
    public bool HasChanges => Changes.Count > 0;
    public bool IsAccepted => Answer == 0;
}
