using CmdBuilder.Application;
using CmdBuilder.Presentation.Services;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>保存していない編集内容を控えておき、異常終了したら次の起動で復元する。</summary>
public sealed class DraftViewModel
{
    private readonly JobEditorViewModel _editor;
    private readonly JobSession _session;
    private readonly IDraftStore _drafts;
    private readonly IDialogService _dialogs;

    public DraftViewModel(JobEditorViewModel editor, JobSession session, IDraftStore drafts, IDialogService dialogs)
    {
        (_editor, _session, _drafts, _dialogs) = (editor, session, drafts, dialogs);
        editor.Committed += Keep;
        session.Saved += Clear;
    }

    /// <summary>編集内容を捨ててよいと決まったので、控えも消す。</summary>
    public void Clear() => _drafts.Clear();

    /// <summary>前回の控えが残っていれば、復元するかを尋ねる。</summary>
    public void OfferRestore()
    {
        foreach (var found in _drafts.FindAbandoned())
        {
            var answer = _dialogs.AskRestore("前回、保存しないまま終了した内容が残っています。復元しますか?\n\n"
                + $"{found.Draft.File ?? "まだ保存していないジョブ"}\n{found.SavedAt:yyyy/MM/dd HH:mm} 時点");
            if (answer == null) return;
            if (answer == true && !Restore(found.Draft)) return;
            _drafts.Discard(found.Id);
            if (answer == true) return; // 残りの控えは、次に起動したときに尋ねる
        }
    }

    private bool Restore(Draft draft)
    {
        try { _editor.Show(_session.Restore(draft)); return true; }
        catch (FormatException ex) { _dialogs.ShowError("控えを読み取れませんでした。\n" + ex.Message); return false; }
    }

    private void Keep()
    {
        if (_session.IsDirty) _drafts.Save(_session.ToDraft());
        else _drafts.Clear();
    }
}
