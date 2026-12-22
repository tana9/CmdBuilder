using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>ログの出力先を変えたり、そのフォルダーを開いたりする。</summary>
public sealed partial class LogFolderViewModel : ObservableObject
{
    private readonly JobEditorViewModel _editor;
    private readonly JobSession _session;
    private readonly IFileSystem _files;
    private readonly IFolderOpener _folders;
    private readonly IDialogService _dialogs;

    public LogFolderViewModel(JobEditorViewModel editor, JobSession session, IFileSystem files, IFolderOpener folders, IDialogService dialogs)
    {
        (_editor, _session, _files, _folders, _dialogs) = (editor, session, files, folders, dialogs);
        editor.StateChanged += UpdateNote;
        editor.RefreshWithState(ChangeCommand);
        UpdateNote();
    }

    /// <summary>初期値から変えているときだけ見せる出力先。変えていなければ空。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNote))]
    public partial string Note { get; private set; } = "";

    public bool HasNote => Note != "";

    private bool CanChange => _editor.CanEdit;
    private string LogDir => _editor.Job.LogDir.Trim();

    private void UpdateNote() => Note = LogDir switch
    {
        Job.DefaultLogDir => "",
        "" => "ログ: cmdと同じ場所",
        var dir => $"ログ: {dir}",
    };

    [RelayCommand(CanExecute = nameof(CanChange))]
    private void Change()
    {
        if (_dialogs.AskLogDir(LogDir, _session.FileFolder) is not { } dir) return;
        _editor.Job.LogDir = dir;
        _editor.Commit();
    }

    [RelayCommand]
    private async Task Open()
    {
        if (Find() is not { } folder)
            _dialogs.ShowError("ログの出力先は、cmdの場所が基準です。先に設定ファイルを保存してください。");
        else if (await Task.Run(() => _files.DirectoryExists(folder))) _folders.Open(folder);
        else _dialogs.ShowInfo($"ログのフォルダーはまだありません。cmdを実行すると作られます。\n{folder}");
    }

    private string? Find()
        => WinPath.IsRooted(LogDir) ? LogDir
            : _session.FileFolder is { } folder ? WinPath.Combine(folder, LogDir)
            : null;
}
