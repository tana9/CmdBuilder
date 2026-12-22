using System.ComponentModel;

using CmdBuilder.Application;
using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>画面全体。役割ごとのViewModelをまとめ、またがる操作だけを受け持つ。</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private const int IssueTab = 1;
    private const int LogTab = 2;
    private const int ImportTab = 3;

    private readonly JobLocator _jobs;
    private readonly IDialogService _dialogs;

    public MainViewModel(JobEditorViewModel editor, StepListViewModel steps, PathStyleViewModel paths, JobFileViewModel file, RecentFilesViewModel recent,
        CmdImportViewModel import, CmdOutputViewModel output, LogFolderViewModel logFolder, ReviewViewModel review,
        TestRunViewModel tests, WindowPlacementViewModel window, NoticeViewModel notice, DraftViewModel drafts,
        JobFolderViewModel jobFolder, OutsideChangeViewModel outside, JobLocator jobs, IDialogService dialogs)
    {
        (Editor, Steps, Paths, File, Recent, Import) = (editor, steps, paths, file, recent, import);
        (Output, LogFolder, Review, Tests, Window, _dialogs) = (output, logFolder, review, tests, window, dialogs);
        (Notice, Drafts, JobFolder, Outside, _jobs) = (notice, drafts, jobFolder, outside, jobs);
        tests.LogCleared += () => SelectedTab = LogTab;
        import.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(import.HasSummary)) ShowImportTab(); };
        // 直し終えるとタブが消えるので、見えるタブに移る
        review.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(review.HasIssues) && !review.HasIssues && SelectedTab == IssueTab) SelectedTab = 0; };
    }

    public JobEditorViewModel Editor { get; }
    public StepListViewModel Steps { get; }
    public PathStyleViewModel Paths { get; }
    public JobFileViewModel File { get; }
    public RecentFilesViewModel Recent { get; }
    public CmdImportViewModel Import { get; }
    public CmdOutputViewModel Output { get; }
    public LogFolderViewModel LogFolder { get; }
    public ReviewViewModel Review { get; }
    public TestRunViewModel Tests { get; }
    public WindowPlacementViewModel Window { get; }
    public NoticeViewModel Notice { get; }
    public DraftViewModel Drafts { get; }
    public JobFolderViewModel JobFolder { get; }
    public OutsideChangeViewModel Outside { get; }

    [ObservableProperty] public partial int SelectedTab { get; set; }

    // 取り込み結果のタブは、結果があるときだけ見える
    private void ShowImportTab()
    {
        if (Import.HasSummary) SelectedTab = ImportTab;
        else if (SelectedTab == ImportTab) SelectedTab = 0;
    }

    private bool CanDrop(DroppedFiles dropped)
        => Editor.CanEdit && dropped.Files is [var file] && (IsJobPlace(file) || dropped.Area switch
        {
            DropArea.ExeFile => FileNames.IsRunnable(file),
            DropArea.StepList => false, // 差し込む位置が分かる一覧に任せる
            _ => FileNames.IsCmd(file),
        });

    private bool IsJobPlace(string file) => FileNames.IsJob(file) || (!FileNames.IsRunnable(file) && File.AcceptsFolder(file));

    /// <summary>画面のどこかに落としたファイルを受け取る。実行ファイルの欄なら、選んでいる行の実行ファイルにする。</summary>
    [RelayCommand(CanExecute = nameof(CanDrop))]
    private void Drop(DroppedFiles dropped)
    {
        if (dropped.Area == DropArea.ExeFile && dropped.Files is [var file] && FileNames.IsRunnable(file)) Steps.SetExe(file);
        else DropFiles(dropped.Files, int.MaxValue);
    }

    /// <summary>エクスプローラーからのドロップ。設定ファイルとそこから作ったcmdは開き、フォルダーは保存先に使い、手書きのcmdは使い道を尋ね、exeなどはステップに加える。</summary>
    public void DropFiles(IReadOnlyList<string> files, int index)
    {
        if (!Editor.CanEdit) return;
        if (files is [var job] && FileNames.IsJob(job)) File.Open(job);
        else if (files is [var folder] && !FileNames.IsRunnable(folder) && File.AcceptsFolder(folder)) File.UseFolder(folder);
        else if (files is [var cmd] && FileNames.IsCmd(cmd)) DropCmd(cmd, index);
        else Steps.AddRunnableFiles(files, index);
    }

    private void DropCmd(string cmd, int index)
    {
        if (_jobs.FindSource(cmd) != null)
        {
            File.Open(cmd);
            return;
        }
        var job = _jobs.Find(cmd);
        switch (_dialogs.AskCmdUse(cmd, job))
        {
            case CmdUse.OpenJob when job != null: File.Open(job); break;
            case CmdUse.Read: File.Open(cmd); break;
            case CmdUse.AddLine: Steps.AddRunnableFiles([cmd], index); break;
        }
    }

    /// <summary>画面を閉じようとしている。閉じてはいけなければ取り消す。</summary>
    [RelayCommand]
    private void Closing(CancelEventArgs e) => e.Cancel = !ConfirmClose();

    /// <summary>画面を閉じてよいか。必要なら保存するかを尋ねる。</summary>
    public bool ConfirmClose()
    {
        if (Tests.IsRunning)
        {
            _dialogs.ShowError("実行中です。終わるのを待つか、中止してから閉じてください。");
            return false;
        }
        if (!File.ConfirmDiscard()) return false;
        Drafts.Clear();
        return true;
    }
}
