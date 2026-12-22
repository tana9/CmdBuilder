using System.IO;

using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>ステップの追加、複製、並べ替え、削除。</summary>
public sealed partial class StepListViewModel : ObservableObject
{
    private readonly JobEditorViewModel _editor;
    private readonly JobSession _session;
    private readonly PathConverter _paths;
    private readonly IFileSystem _files;
    private readonly NoticeViewModel _notice;
    private readonly IDialogService _dialogs;
    private readonly IClipboardService _clipboard;

    public StepListViewModel(JobEditorViewModel editor, JobSession session, PathConverter paths, IFileSystem files,
        NoticeViewModel notice, IDialogService dialogs, IClipboardService clipboard)
    {
        (_editor, _session, _paths, _files, _notice, _dialogs, _clipboard) = (editor, session, paths, files, notice, dialogs, clipboard);
        editor.RefreshWithState(AddRowCommand, PasteCommand, DuplicateCommand, MoveUpCommand, MoveDownCommand, DeleteCommand, ToggleEnabledCommand,
            StopOnErrorCommand, ContinueOnErrorCommand);
    }

    private bool CanEdit => _editor.CanEdit;
    // 行を消している途中は SelectedStep が一覧にないことがあるので、一覧にある行だけで判断する
    private bool HasRows => _editor.SelectedSteps.Count > 0;
    private bool CanChangeSelection => CanEdit && HasRows;
    private bool CanToggle => CanEdit && SelectedExes.Any();
    private bool CanStopOnError => CanEdit && SelectedExes.Any(s => !s.StopOnError);
    private bool CanContinueOnError => CanEdit && SelectedExes.Any(s => s.StopOnError);
    private bool CanMoveUp => CanChangeSelection && SelectedIndexes.First() > 0;
    private bool CanMoveDown => CanChangeSelection && SelectedIndexes.Last() < _editor.Job.Steps.Count - 1;

    private IEnumerable<StepViewModel> SelectedExes => _editor.SelectedSteps.Where(s => s.IsExe);
    private IEnumerable<int> SelectedIndexes => _editor.SelectedSteps.Select(_editor.Job.Steps.IndexOf);

    /// <summary>選んでいる行の次。選んでいなければ末尾。</summary>
    private int InsertIndex => HasRows ? SelectedIndexes.Last() + 1 : _editor.Job.Steps.Count;

    // ---- 追加 ----

    /// <summary>行を足したので、画面が実行ファイルの欄に移る合図。</summary>
    public event EventHandler? PathRequested;

    /// <summary>空の行を足す。実行ファイルは、続けて右側で指定してもらう。名前だけならコメント行になる。</summary>
    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void AddRow()
    {
        Insert([new StepViewModel { IsNew = true }], InsertIndex);
        PathRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>コピーしたファイルか、1行に1つずつ書いたパスを追加する。</summary>
    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Paste()
    {
        var files = _clipboard.GetFiles();
        if (files.Count == 0) files = PathsIn(_clipboard.GetText());
        if (files.Count == 0) _dialogs.ShowError("クリップボードにパスがありません。実行ファイルか、パスをコピーしてください。");
        else AddRunnableFiles(files, InsertIndex);
    }

    [RelayCommand(CanExecute = nameof(CanChangeSelection))]
    private void Duplicate()
    {
        List<StepViewModel> copies = [.. _editor.SelectedSteps.Select(s => StepViewModel.From(s.ToModel()))];
        Insert(copies, InsertIndex);
        _editor.Select(copies);
    }

    /// <summary>実行できるファイルだけを追加し、それ以外があれば知らせる。</summary>
    public void AddRunnableFiles(IReadOnlyList<string> files, int index)
    {
        var runnable = files.Where(FileNames.IsRunnable).ToList();
        AddFiles(runnable, Math.Min(index, _editor.Job.Steps.Count));
        if (runnable.Count < files.Count) _dialogs.ShowError("追加できるのは exe / cmd / bat です。それ以外は追加しませんでした。");
    }

    private void AddFiles(IReadOnlyList<string> files, int index)
        => Insert([.. ConfirmUnc([.. files.Select(Shorten)]).Select(f => new StepViewModel { Name = Path.GetFileNameWithoutExtension(f), Path = f })], index);

    private string Shorten(string file) => _paths.Shorten(file, _session.FileFolder);

    private IReadOnlyList<string> ConfirmUnc(IReadOnlyList<string> files)
    {
        var unc = files.Select(f => _files.ToUnc(f) ?? f).ToList();
        return !files.SequenceEqual(unc) && _dialogs.Ask(
            "ネットワークドライブのファイルが含まれています。\nタスクスケジューラなどでは見えないことがあるため、\\\\サーバー\\共有 の形に変換しますか?", "変換する", "そのまま使う")
            ? unc : files;
    }

    // 続けて追加しやすいよう、最後に加えた行を選ぶ
    private void Insert(List<StepViewModel> steps, int index)
    {
        if (steps.Count == 0) return;
        foreach (var s in steps) _editor.Job.Steps.Insert(index++, s);
        _editor.Select([steps[^1]]);
    }

    private static List<string> PathsIn(string text) => [.. text.Split(['\r', '\n'])
        .Select(line => line.Trim().Trim('"').Trim())
        .Where(line => line != "")];

    // ---- 並べ替えと削除 ----

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp()
    {
        if (CanMoveUp) Shift(_editor.SelectedSteps, -1);
    }

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown()
    {
        if (CanMoveDown) Shift(_editor.SelectedSteps.Reverse(), 1);
    }

    // 進む側の行から動かすと、離れた行を選んでいても間隔が保たれる
    private void Shift(IEnumerable<StepViewModel> steps, int offset)
    {
        var rows = _editor.Job.Steps;
        foreach (var s in steps.ToList()) rows.Move(rows.IndexOf(s), rows.IndexOf(s) + offset);
    }

    /// <summary>ドラッグした行を、まとめて差し込む。</summary>
    /// <param name="index">差し込む位置。動かす前の並びで数える。</param>
    public void Drop(IReadOnlyList<StepViewModel> steps, int index)
    {
        var rows = _editor.Job.Steps;
        var moved = rows.Where(steps.Contains).ToList();
        if (!CanEdit || moved.Count == 0) return;

        List<StepViewModel> order = [.. rows.Take(index).Except(moved), .. moved, .. rows.Skip(index).Except(moved)];
        for (var i = 0; i < order.Count; i++)
        {
            var from = rows.IndexOf(order[i]);
            if (from != i) rows.Move(from, i);
        }
        _editor.Select(moved);
    }

    /// <summary>選んだ行の有効・無効を切り替える。混ざっていれば、まず有効にそろえる。</summary>
    [RelayCommand(CanExecute = nameof(CanToggle))]
    private void ToggleEnabled()
    {
        var enable = SelectedExes.Any(s => !s.Enabled);
        foreach (var s in SelectedExes) s.Enabled = enable;
    }

    /// <summary>選んだ行を、失敗したら中断するようにする。</summary>
    [RelayCommand(CanExecute = nameof(CanStopOnError))]
    private void StopOnError() => SetStopOnError(true);

    /// <summary>選んだ行を、失敗しても次へ進むようにする。</summary>
    [RelayCommand(CanExecute = nameof(CanContinueOnError))]
    private void ContinueOnError() => SetStopOnError(false);

    private void SetStopOnError(bool stop)
    {
        foreach (var s in SelectedExes.ToList()) s.StopOnError = stop;
    }

    [RelayCommand(CanExecute = nameof(CanChangeSelection))]
    private void Delete()
    {
        if (!CanChangeSelection) return;
        var index = SelectedIndexes.First();
        foreach (var s in _editor.SelectedSteps) _editor.Job.Steps.Remove(s);
        _editor.SelectAt(index);
    }

    // ---- 選んでいる行 ----

    [RelayCommand]
    private void BrowseExe()
    {
        if (_dialogs.OpenExe() is { } file) SetExe(file);
    }

    /// <summary>選んでいる行の実行ファイルを、このファイルにする。</summary>
    public void SetExe(string file)
    {
        if (!CanEdit || _editor.SelectedStep is not { } s) return;
        s.Path = ConfirmUnc([Shorten(file)])[0];
        s.FillName();
    }
}
