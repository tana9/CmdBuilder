using CmdBuilder.Domain;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

public sealed partial class StepViewModel : ObservableObject
{
    /// <summary>実行する行か。入力した内容で決まり、そうでなければコメント行になる。</summary>
    public bool IsExe => ToModel().IsExe;
    public bool IsComment => !IsExe;

    /// <summary>無効にした行か。</summary>
    public bool IsOff => IsExe && !Enabled;

    /// <summary>名前。1行目が見出しで、2行目からは補足。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Note), nameof(Notes), nameof(ListName), nameof(IsExe), nameof(IsComment), nameof(IsOff), nameof(IsUnread))]
    public partial string Name { get; set; } = "";

    public string Title => ToModel().Title;

    /// <summary>一覧に見せる、補足の最初の行。</summary>
    public string Note => ToModel().Notes.FirstOrDefault("");
    public string Notes => string.Join("\n", ToModel().Notes);

    /// <summary>一覧に見せる名前。足したばかりの行も、あることが分かるようにする。</summary>
    public string ListName => Title == "" ? "(名前なし)" : Title;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PathFolder), nameof(PathFile), nameof(IsExe), nameof(IsComment), nameof(IsOff), nameof(IsUnread))]
    public partial string Path { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExe), nameof(IsComment), nameof(IsOff), nameof(IsUnread))]
    public partial string Args { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExe), nameof(IsComment), nameof(IsOff), nameof(IsUnread))]
    public partial string TestArgs { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExe), nameof(IsComment), nameof(IsOff), nameof(IsUnread))]
    public partial string WorkDir { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsExe), nameof(IsComment), nameof(IsOff), nameof(IsUnread))]
    public partial bool StopOnError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOff))]
    public partial bool Enabled { get; set; } = true;

    /// <summary>一覧で幅が足りないときも、exeの名前は必ず見せるために分けたもの。</summary>
    public string PathFolder => Path[..PathSplit];
    public string PathFile => Path[PathSplit..];
    private int PathSplit => Math.Max(0, Path.LastIndexOfAny(['\\', '/']));

    /// <summary>cmdと実行ログに出るものと同じ番号。コメント行では空。保存しない。</summary>
    [ObservableProperty] public partial string Number { get; set; } = "";

    /// <summary>足したばかりで、まだ何も入力していない行か。入力するか別の行に移るまでは、未入力をエラーとして見せない。</summary>
    public bool IsNew { get; set; }

    /// <summary>直近のテスト結果。保存しない。</summary>
    [ObservableProperty] public partial string Status { get; set; } = "";

    /// <summary>直近のチェックで見つかった問題。保存しない。</summary>
    [ObservableProperty] public partial StepIssues Issues { get; set; } = StepIssues.None;

    /// <summary>一覧で選んでいるか。保存しない。</summary>
    [ObservableProperty] public partial bool IsSelected { get; set; }

    /// <summary>手書きのcmdから読み取れずに残っている行か。</summary>
    public bool IsUnread => ToModel().IsUnread;

    /// <summary>
    /// 名前がまだなければ、実行ファイルの名前を入れる。すでにある名前は変えない。
    /// 「net use X: \\server\share」のように1行で書いたコマンドは、引数の欄に分ける。
    /// </summary>
    [RelayCommand]
    public void FillName()
    {
        if (ShellCommand.Split(Path) is { } command)
        {
            if (command.Args != "") (Path, Args) = (command.Name, $"{command.Args} {Args}".Trim());
            if (Name.Trim() == "" && ShellCommand.IsName(Path)) Name = ShellCommand.Title(command.Name, Args.Trim());
        }
        if (Name.Trim() == "") Name = System.IO.Path.GetFileNameWithoutExtension(Path.Trim());
    }

    // エクスプローラーの「パスのコピー」は " で囲まれている
    partial void OnPathChanged(string value)
    {
        if (value.Length >= 2 && value.StartsWith('"') && value.EndsWith('"')) Path = value[1..^1];
    }

    public static StepViewModel From(Step s) => new()
    {
        Name = s.Name,
        Path = s.Path,
        Args = s.Args,
        TestArgs = s.TestArgs,
        WorkDir = s.WorkDir,
        StopOnError = s.OnError == OnError.Stop,
        Enabled = s.Enabled,
    };

    public Step ToModel() => new()
    {
        Name = Name.ReplaceLineEndings("\n"),
        Path = Path,
        Args = Args,
        TestArgs = TestArgs,
        WorkDir = WorkDir,
        OnError = StopOnError ? OnError.Stop : OnError.Continue,
        Enabled = Enabled,
    };
}
