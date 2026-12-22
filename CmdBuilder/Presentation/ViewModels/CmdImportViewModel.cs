using System.IO;

using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Domain.Importing;
using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.ComponentModel;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>手書きのcmdを新しいジョブとして開き、確認してほしい点を見せる。</summary>
public sealed partial class CmdImportViewModel(JobEditorViewModel editor, JobSession session, CmdImporter importer, IDialogService dialogs)
    : ObservableObject
{
    /// <summary>取り込んだ結果。見ながら直せるよう、別のジョブを開くまで残す。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSummary))]
    public partial string Summary { get; private set; } = "";

    public bool HasSummary => Summary != "";

    public void Clear() => Summary = "";

    public void Open(string file)
    {
        CmdImport import;
        try { import = importer.Import(file); }
        catch (Exception ex) when (ex is FormatException || ex.IsFileError) { dialogs.ShowError(ex.Message); return; }

        editor.Show(session.Import(import.Job, file));
        Clear(); // 同じ結果でも、読み取り直したことが伝わるようにする
        Summary = Describe(import);
    }

    private static string Describe(CmdImport import)
    {
        var message = $"{import.Job.Steps.Count(s => s.IsExe)}件の実行ファイルを読み取りました。元のcmdと見比べて確認してください。";
        if (import.Unread.Count > 0)
            message += $"\n\n読み取れなかった行 {import.Unread.Count}件 (一覧に「{Step.UnreadMark}」のコメントで残しました)\n" + string.Join("\n", import.Unread);
        if (import.Notes.Count > 0) message += "\n\n確認してほしい点\n" + string.Join("\n", import.Notes.Select(n => "・" + n));
        return message;
    }
}
