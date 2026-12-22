using System.IO;

using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>設定ファイルを開く・保存する。未保存の変更の確認も受け持つ。</summary>
public sealed partial class JobFileViewModel : ObservableObject
{
    private const string Untitled = "無題";

    private readonly JobEditorViewModel _editor;
    private readonly JobSession _session;
    private readonly JobLocator _jobs;
    private readonly PathConverter _paths;
    private readonly IFileSystem _files;
    private readonly CmdImportViewModel _import;
    private readonly RecentFilesViewModel _recent;
    private readonly NoticeViewModel _notice;
    private readonly IDialogService _dialogs;
    private Task<bool>? _applying;
    private string? _shownFile; // 場所の欄に出しているファイル

    public JobFileViewModel(JobEditorViewModel editor, JobSession session, JobLocator jobs, PathConverter paths, IFileSystem files,
        SaveLocationViewModel saveLocation, CmdImportViewModel import, RecentFilesViewModel recent, NoticeViewModel notice, IDialogService dialogs)
    {
        (_editor, _session, _jobs, _paths, _files, SaveLocation) = (editor, session, jobs, paths, files, saveLocation);
        (_import, _recent, _notice, _dialogs) = (import, recent, notice, dialogs);
        editor.Committed += UpdateTitle;
        editor.RefreshWithState(NewCommand, OpenCommand, OpenRecentCommand, BrowseLocationCommand);
        UpdateTitle();
    }

    /// <summary>設定ファイルの場所の入力欄。</summary>
    public SaveLocationViewModel SaveLocation { get; }

    [ObservableProperty] public partial string Title { get; private set; } = "";

    /// <summary>保存していない変更があるか。</summary>
    [ObservableProperty] public partial bool IsDirty { get; private set; }

    /// <summary>場所を決めただけで、まだファイルを作っていないか。</summary>
    [ObservableProperty] public partial bool IsPlanned { get; private set; }

    private bool CanEdit => _editor.CanEdit;

    private void UpdateTitle()
    {
        // 編集のたびに呼ばれるので、入力の途中なら残す
        if (_shownFile != _session.File) SaveLocation.Show(_session.File ?? "");
        _shownFile = _session.File;
        IsPlanned = _session.IsPlanned;
        IsDirty = _session.IsDirty;
        Title = $"{(IsDirty ? "● " : "")}{(_session.File is { } f ? Path.GetFileName(f) : Untitled)} - CmdBuilder";
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void New()
    {
        if (!ConfirmDiscard()) return;
        StartNew();
    }

    private void StartNew()
    {
        _import.Clear();
        SaveLocation.Reset();
        _editor.Show(_session.New());
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Open()
    {
        if (ConfirmDiscard() && _dialogs.OpenJob() is { } file) Load(file);
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void OpenRecent(string file)
    {
        if (ConfirmDiscard() && !Load(file) && _dialogs.Ask($"最近使ったファイルの一覧から外しますか?\n{file}", "外す", "残す")) _recent.Remove(file);
    }

    /// <summary>今の変更を捨ててよいか確かめてから、設定ファイルかcmdを開く。</summary>
    public void Open(string file)
    {
        if (ConfirmDiscard()) Load(file);
    }

    private bool Load(string file)
        => !FileNames.IsCmd(file) ? LoadJob(file)
            : _jobs.FindSource(file) is { } job ? LoadSource(file, job)
            : Import(file);

    private bool Import(string cmd)
    {
        SaveLocation.Reset();
        _import.Open(cmd);
        UpdateTitle();
        return true;
    }

    private bool LoadSource(string cmd, string job)
    {
        if (!LoadJob(job)) return false;
        _notice.Show($"{Path.GetFileName(cmd)} の元の設定ファイルを開きました: {Path.GetFileName(job)}");
        return true;
    }

    private bool LoadJob(string file)
    {
        Job job;
        try { job = _session.Open(file); }
        catch (Exception ex) when (ex is FormatException || ex.IsFileError) { _dialogs.ShowError(ex.Message); return false; }
        _editor.Show(job);
        _import.Clear();
        SaveLocation.Reset();
        _recent.Add(file);
        if (job.Dropped.Count > 0)
            _dialogs.ShowInfo("「成功とみなす終了コード」の指定はなくなり、0以外はすべて失敗とみなすようになりました。次の行の指定は使われません。\n\n"
                + string.Join("\n", job.Dropped) + "\n\n今あるcmdは、「保存してcmdを更新」を押すまで変わりません。");
        return true;
    }

    // ---- 場所の入力 ----

    /// <summary>入力された場所に移る。今あるファイルなら開き、無ければ新しいジョブの保存先にする。</summary>
    /// <returns>今のジョブの作業を続けてよければ true。別のジョブに移ったか、入力に誤りがあれば false。</returns>
    [RelayCommand]
    public Task<bool> ApplyLocation() => _applying is { IsCompleted: false } running ? running : _applying = ApplyLocationAsync();

    private async Task<bool> ApplyLocationAsync()
    {
        if (!CanEdit) return true;
        if (!SaveLocation.IsEdited || SaveLocation.IsEmpty)
        {
            SaveLocation.Reset();
            return true;
        }
        if (await SaveLocation.ReadAsync() is not { } location) return false;
        if (location.File.Equals(_session.File, StringComparison.OrdinalIgnoreCase))
        {
            SaveLocation.Reset();
            return true;
        }
        if (!location.Exists) return PlanNew(location.File);
        if (ConfirmDiscard()) Load(location.File);
        else SaveLocation.Reset();
        return false;
    }

    private bool PlanNew(string file)
    {
        // まだファイルのないジョブなら、場所を決めるか、決め直しただけ
        var copy = _session.File == null || _session.IsPlanned ? true : _dialogs.AskCopy(file);
        if (copy == null || (copy == false && !ConfirmDiscard()))
        {
            SaveLocation.Reset();
            return false;
        }
        if (copy == false) StartNew();
        Plan(file);
        return copy == true;
    }
    private void Plan(string file)
    {
        _editor.SetPaths(JobFor(file));
        _session.Plan(file);
        SaveLocation.Reset();
        _editor.Commit(); // 相対パスの基準が決まったので、表示とチェックをやり直す
    }

    /// <summary>入力をやめて、決まっている場所に戻す。</summary>
    [RelayCommand]
    private void CancelLocation() => SaveLocation.Reset();

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task BrowseLocation()
    {
        if (_dialogs.ChooseJobLocation(_session.Name, _session.Folder) is not { } file) return;
        SaveLocation.Input = file;
        await ApplyLocation();
    }

    /// <summary>落としたものが、ジョブを作る場所に使えるフォルダーか。</summary>
    public bool AcceptsFolder(string path) => CanEdit && _files.DirectoryExists(path);

    /// <summary>このフォルダーに作る。続けて名前を入力してもらう。</summary>
    public void UseFolder(string folder)
        => SaveLocation.Ask(folder.TrimEnd('\\') + "\\" + (_session is { IsPlanned: true, File: { } f } ? Path.GetFileName(f) : ""));
    // ---- 保存 ----

    [RelayCommand]
    private async Task Save()
    {
        if (await ApplyLocation()) SaveTo(_session.File);
    }

    [RelayCommand]
    private void SaveAs() => SaveTo(null);

    /// <summary>この設定ファイルに保存するときの内容。exeの場所は、できるだけcmdからの相対パスにする。</summary>
    public Job JobFor(string file)
    {
        var job = _editor.Snapshot();
        _paths.Relocate(job, _session.FileFolder, WinPath.Directory(file));
        return job;
    }

    /// <param name="file">null なら保存先を尋ねる。</param>
    /// <returns>保存したら true。</returns>
    public bool SaveTo(string? file)
    {
        _editor.Commit();
        file ??= _dialogs.SaveJob(_session.Name, _session.Folder);
        if (file == null) return false;
        if (_session.IsPlanned && file == _session.File && _files.FileExists(file)
            && !_dialogs.Ask($"場所を決めたあとに、同じ名前のファイルができています。上書きしますか?\n{file}", "上書きする")) return false;
        if (!ConfirmOutsideChange(file)) return false;
        var before = _editor.Snapshot();
        _editor.SetPaths(JobFor(file));
        try { _session.Save(file); }
        catch (Exception ex) when (ex.IsFileError)
        {
            _editor.SetPaths(before);
            _dialogs.ShowError(ex.Message);
            return false;
        }
        SaveLocation.Reset();
        _editor.Commit(); // 相対パスの基準が決まったので、表示とチェックをやり直す
        _recent.Add(file);
        _notice.Show($"保存しました: {Path.GetFileName(file)}");
        return true;
    }

    /// <summary>ほかで書き換えられた設定ファイルを、気づかずに上書きしないよう確かめる。</summary>
    private bool ConfirmOutsideChange(string file)
    {
        if (!file.Equals(_session.File, StringComparison.OrdinalIgnoreCase)) return true;
        try
        {
            return _session.FindOutsideChange() is not { } change || _session.HasSameContent(change)
                || _dialogs.Ask($"設定ファイルがほかで変更されています。画面の内容で上書きしますか?\n{file}", "上書きする");
        }
        catch (Exception ex) when (ex.IsFileError) { _dialogs.ShowError(ex.Message); return false; }
    }

    /// <summary>未保存の変更があれば、保存するかを尋ねる。</summary>
    /// <returns>続けてよければ true。</returns>
    public bool ConfirmDiscard()
    {
        _editor.Commit();
        if (!_session.IsDirty) return true;
        return _dialogs.AskSave() switch
        {
            true => SaveTo(_session.File),
            false => true,
            null => false,
        };
    }
}
