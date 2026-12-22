using System.IO;
using System.Windows;
using System.Windows.Interop;

using CmdBuilder.Domain;
using CmdBuilder.Presentation.Services;

using Microsoft.Win32;

namespace CmdBuilder.Presentation.Dialogs;

public sealed class DialogService(IClipboardService clipboard) : IDialogService
{
    private const string TomlFilter = "ジョブ定義 (*.toml)|*.toml";
    private const string ExeFilter = "実行ファイル (*.exe;*.cmd;*.bat)|*.exe;*.cmd;*.bat|すべてのファイル|*.*";

    private static Window Owner => System.Windows.Application.Current.MainWindow;

    public bool IsOpen => ComponentDispatcher.IsThreadModal;

    public void ShowInfo(string message) => Show(message, MessageKind.Info, 0, "OK");
    public void ShowError(string message) => Show(message, MessageKind.Error, 0, "OK");

    // うっかり進まないよう、最初は取り消す側を選んでおく
    public bool Ask(string message, string yes, string no) => Show(message, MessageKind.Warning, 1, yes, no) == 0;

    public bool? AskSave() => ToAnswer(Show("変更を保存しますか?", MessageKind.Question, 0, "保存する", "保存しない", "キャンセル"));

    public bool? AskCopy(string file) => Show($"新しいジョブを作ります。今の内容をコピーしますか?\n{file}", MessageKind.Question, 0, "空から始める", "コピーする", "キャンセル") switch
    {
        0 => false,
        1 => true,
        _ => null,
    };

    public CmdUse? AskCmdUse(string cmd, string? job)
    {
        List<(CmdUse Use, string Button, string Note)> choices =
        [
            (CmdUse.Read, "中身を読み取る", "一覧に展開し、新しいジョブとして開きます"),
            (CmdUse.AddLine, "1行として追加", "このcmdを呼び出す行を、今のジョブに加えます"),
        ];
        if (job != null)
            choices.Insert(0, (CmdUse.OpenJob, "設定ファイルを開く", $"同じ場所の {Path.GetFileName(job)} を開きます。cmdの中身とは違うことがあります"));

        var message = $"このcmdをどう取り込みますか?\n{cmd}\n\n" + string.Join("\n", choices.Select(c => $"{c.Button}: {c.Note}"));
        var answer = Show(message, MessageKind.Question, 0, [.. choices.Select(c => c.Button), "キャンセル"]);
        return answer >= 0 && answer < choices.Count ? choices[answer].Use : null;
    }

    public bool ConfirmUpdate(string message, IReadOnlyList<string> warnings, IReadOnlyList<DiffLine> changes, bool careful)
    {
        var viewModel = new UpdateViewModel(message, warnings, changes, careful);
        new UpdateWindow(viewModel) { Owner = Owner }.ShowDialog();
        return viewModel.IsAccepted;
    }

    public bool? AskRestore(string message) => ToAnswer(Show(message, MessageKind.Question, 0, "復元する", "捨てる", "あとで決める"));

    private static bool? ToAnswer(int button) => button switch { 0 => true, 1 => false, _ => null };

    private int Show(string message, MessageKind kind, int focused, params string[] buttons)
    {
        var viewModel = new MessageViewModel(message, kind, focused, buttons, clipboard);
        new MessageWindow(viewModel) { Owner = Owner }.ShowDialog();
        return viewModel.Answer;
    }

    public string? AskLogDir(string current, string? cmdFolder)
    {
        LogDirWindow? window = null;
        var viewModel = new LogDirViewModel(current, cmdFolder, start => ChooseFolder(window, start));
        window = new LogDirWindow(viewModel) { Owner = Owner };
        window.ShowDialog();
        return viewModel.IsAccepted ? viewModel.LogDir : null;
    }

    private static string? ChooseFolder(Window? owner, string start)
    {
        var dialog = new OpenFolderDialog { Title = "ログの出力先", InitialDirectory = start };
        return dialog.ShowDialog(owner) == true ? dialog.FolderName : null;
    }

    public string? OpenJob() => Show(new OpenFileDialog { Filter = "ジョブ定義とcmd (*.toml;*.cmd;*.bat)|*.toml;*.cmd;*.bat" });
    public string? SaveJob(string fileName, string directory)
        => Show(new SaveFileDialog { Filter = TomlFilter, FileName = fileName, InitialDirectory = directory });
    public string? ChooseJobLocation(string fileName, string directory) => Show(new SaveFileDialog
    {
        Title = "設定ファイルの場所 (今あるファイルを選ぶと開きます)",
        Filter = TomlFilter,
        FileName = fileName,
        InitialDirectory = directory,
        OverwritePrompt = false,
    });

    public string? OpenExe() => Show(new OpenFileDialog { Filter = ExeFilter });

    private static string? Show(FileDialog dialog) => dialog.ShowDialog(Owner) == true ? dialog.FileName : null;
}
