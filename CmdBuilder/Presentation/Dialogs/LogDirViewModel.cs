using CmdBuilder.Domain;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.Dialogs;

/// <summary>ログの出力先を入力するか、フォルダーから選ぶ。</summary>
/// <param name="chooseFolder">フォルダーを選んでもらう。引数は最初に開く場所で、やめたら null。</param>
public sealed partial class LogDirViewModel(string current, string? cmdFolder, Func<string, string?> chooseFolder) : ObservableObject
{
    [ObservableProperty] public partial string Input { get; set; } = current;

    public string ResetLabel { get; } = $"{Job.DefaultLogDir} に戻す";

    /// <summary>入力した出力先。空なら初期値。</summary>
    public string LogDir => Input.Trim().Trim('"') is { Length: > 0 } dir ? dir : Job.DefaultLogDir;

    public bool IsAccepted { get; private set; }

    /// <summary>入力が終わったので、画面を閉じてほしい。</summary>
    public event EventHandler? CloseRequested;

    /// <summary>cmdと一緒に動かせる場所なら、フォルダーごと移しても動くよう相対パスにする。</summary>
    public static string Shorten(string folder, string? cmdFolder)
        => cmdFolder == null ? folder : WinPath.Relative(cmdFolder, folder) ?? folder;

    [RelayCommand]
    private void Browse()
    {
        if (chooseFolder(cmdFolder ?? "") is { } folder) Input = Shorten(folder, cmdFolder);
    }

    [RelayCommand]
    private void Reset() => Input = Job.DefaultLogDir;

    [RelayCommand]
    private void Accept()
    {
        IsAccepted = true;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
