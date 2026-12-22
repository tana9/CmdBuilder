using CmdBuilder.Application;
using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>設定ファイルがほかで書き換えられたら、その内容を画面に読み込み直す。</summary>
public sealed partial class OutsideChangeViewModel
{
    private readonly JobEditorViewModel _editor;
    private readonly JobSession _session;
    private readonly NoticeViewModel _notice;
    private readonly IDialogService _dialogs;
    private string? _reported;

    public OutsideChangeViewModel(JobEditorViewModel editor, JobSession session, NoticeViewModel notice, IDialogService dialogs)
        => (_editor, _session, _notice, _dialogs) = (editor, session, notice, dialogs);

    /// <summary>ほかで書き換えられていれば、画面に反映する。この画面に戻ってきたときに呼ぶ。</summary>
    [RelayCommand]
    private async Task Check()
    {
        if (!CanApply) return;
        OutsideChange? change;
        try { change = await Task.Run(_session.FindOutsideChange); }
        catch (Exception ex) when (ex.IsFileError) { return; } // 書き込みの途中など。次に戻ってきたときに調べ直す
        // 待つ間に、保存したり別のファイルを開いたりしたかもしれない
        if (change != null && CanApply && _session.IsCurrent(change)) Apply(change);
    }

    // ほかの確認画面が出ているあいだは待つ。閉じるとこの画面に戻るので、また呼ばれる
    private bool CanApply => _editor.CanEdit && !_dialogs.IsOpen;

    private void Apply(OutsideChange change)
    {
        _editor.Commit();
        if (change.Content == null)
        {
            Report(change);
            return;
        }
        _reported = null;
        if (_session.HasSameContent(change)) Keep(change);
        else if (!_session.IsDirty || AskReload(change)) Reload(change);
        else Keep(change);
    }

    /// <summary>同じ誤りを、戻ってくるたびに出さない。</summary>
    private void Report(OutsideChange change)
    {
        if (change.Text == _reported) return;
        _reported = change.Text;
        _dialogs.ShowError($"設定ファイルがほかで変更されましたが、読み取れません。画面の内容はそのままです。\n{change.File}\n\n{change.Error}");
    }

    private bool AskReload(OutsideChange change)
        => _dialogs.Ask("設定ファイルがほかで変更されました。画面にも、保存していない変更があります。どちらを使いますか?\n"
            + $"{change.File}\n\n画面の内容を残して保存すると、ファイルの変更は上書きされます。", "ファイルの内容を読み込む", "画面の内容を残す");

    private void Reload(OutsideChange change)
    {
        _editor.Show(_session.Reload(change), _editor.SelectedIndex);
        _notice.Show("設定ファイルの変更を読み込みました。cmdには「保存してcmdを更新」で反映します");
    }

    private void Keep(OutsideChange change)
    {
        _session.Accept(change);
        _editor.Commit(); // 未保存の印を付け直す
    }
}
