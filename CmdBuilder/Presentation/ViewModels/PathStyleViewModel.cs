using CmdBuilder.Application;
using CmdBuilder.Domain;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>実行ファイルと作業フォルダーの場所を、cmdからの相対パスと絶対パスの間で切り替える。</summary>
public sealed partial class PathStyleViewModel : ObservableObject
{
    private readonly JobEditorViewModel _editor;
    private readonly JobSession _session;
    private readonly PathConverter _paths;
    private readonly NoticeViewModel _notice;

    public PathStyleViewModel(JobEditorViewModel editor, JobSession session, PathConverter paths, NoticeViewModel notice)
    {
        (_editor, _session, _paths, _notice) = (editor, session, paths, notice);
        editor.Committed += CountAbsolutePaths;
        editor.StateChanged += ShowToggle;
        editor.RefreshWithState(ToggleCommand, UseRelativeCommand, UseAbsoluteCommand, UseRelativeForAllCommand);
        ShowToggle();
    }

    private bool CanEdit => _editor.CanEdit;
    private bool CanUseRelative => CanEdit && _editor.SelectedSteps.Any(s => Changes(s, Shorten));
    private bool CanUseAbsolute => CanEdit && _editor.SelectedSteps.Any(s => Changes(s, Expand));

    private string Shorten(string path) => _paths.Shorten(path, _session.FileFolder);
    private string Expand(string path) => _paths.ExpandToShare(path, _session.FileFolder);

    private static bool Changes(StepViewModel step, Func<string, string> convert)
    {
        return step.IsExe && ((!ShellCommand.IsName(step.Path) && Differs(step.Path)) || Differs(step.WorkDir));

        bool Differs(string path) => path.Trim() != "" && convert(path) != path;
    }

    // ---- 編集している行 ----

    /// <summary>押すとどちらになるか。</summary>
    [ObservableProperty] public partial string ToggleLabel { get; private set; } = "";

    /// <summary>切り替えの説明。押せないときは、その理由。</summary>
    [ObservableProperty] public partial string ToggleHint { get; private set; } = "";

    private string Current => _editor.SelectedStep?.Path.Trim() ?? "";
    private bool IsRelative => !ShellCommand.IsName(Current) && WinPath.IsRelative(Current);
    private Func<string, string> Toggled => IsRelative ? Expand : Shorten;
    private bool CanToggle => CanEdit && Current != "" && !ShellCommand.IsName(Current) && Toggled(Current) != Current;

    private void ShowToggle()
    {
        ToggleLabel = IsRelative ? "絶対パスにする" : "相対パスにする";
        ToggleHint = Current == "" ? "実行ファイルを指定すると、切り替えられます"
            : ShellCommand.IsName(Current) ? "Windowsのコマンドなので、場所の指定はありません"
            : _session.FileFolder == null ? "「設定ファイル」の場所を決めると、切り替えられます"
            : Toggled(Current) == Current ? "cmdと同じ共有の中か、cmdのフォルダーの中にないため、相対パスにできません"
            : "指す場所は変えずに、書き方だけを切り替えます。作業フォルダーも一緒に変わります";
    }

    [RelayCommand(CanExecute = nameof(CanToggle))]
    private void Toggle()
    {
        if (_editor.SelectedStep is { } step) Apply([step], Toggled);
    }

    // ---- 選んだ行 ----

    [RelayCommand(CanExecute = nameof(CanUseRelative))]
    private void UseRelative() => Apply(_editor.SelectedSteps, Shorten);

    [RelayCommand(CanExecute = nameof(CanUseAbsolute))]
    private void UseAbsolute() => Apply(_editor.SelectedSteps, Expand);

    // ---- すべての行 ----

    /// <summary>cmdからの相対パスに直せる、絶対パスの行の数。保存する前は、保存するときに直すので 0。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAbsolutePaths), nameof(UseRelativeForAllLabel))]
    public partial int AbsolutePathCount { get; private set; }

    public bool HasAbsolutePaths => AbsolutePathCount > 0;
    public string UseRelativeForAllLabel => $"{AbsolutePathCount}件を相対パスにする";

    private void CountAbsolutePaths() => AbsolutePathCount = _editor.Job.Steps.Count(s => Changes(s, Shorten));

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void UseRelativeForAll()
        => _notice.Show($"{Apply(_editor.Job.Steps, Shorten)}件の場所を、cmdからの相対パスにしました");

    /// <returns>変わった行の数。</returns>
    private int Apply(IEnumerable<StepViewModel> rows, Func<string, string> convert)
    {
        List<int> targets = [.. rows.Select(_editor.Job.Steps.IndexOf)];
        var job = _editor.Snapshot();
        PathConverter.Convert(targets.Select(i => job.Steps[i]), convert);
        return _editor.SetPaths(job);
    }
}
