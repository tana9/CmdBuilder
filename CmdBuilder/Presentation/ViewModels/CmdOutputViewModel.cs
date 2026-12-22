using System.IO;

using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Domain.Generation;
using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>設定ファイルを保存し、同じ場所にある同じ名前のcmdを作り直す。</summary>
public sealed partial class CmdOutputViewModel(JobEditorViewModel editor, JobSession session, JobFileViewModel jobFile,
    ICmdFileStore cmdFiles, IssueDialogs issues, NoticeViewModel notice, IDialogService dialogs)
{
    [RelayCommand]
    private async Task UpdateCmd()
    {
        if (!await jobFile.ApplyLocation()) return;
        var job = editor.Snapshot();
        if (await issues.CheckBeforeUpdateAsync(job) is not { } warnings) return;

        // 確認していない内容を書き出さないよう、待つ間に編集されていたらやめる
        var cmd = CmdGenerator.Generate(job);
        if (CmdGenerator.Generate(editor.Snapshot()) != cmd)
        {
            dialogs.ShowError("確認している間に内容が変わったため、更新しませんでした。もう一度実行してください。");
            return;
        }
        if ((session.File ?? dialogs.SaveJob(session.Name, session.Folder)) is { } file) SaveBoth(file, CmdGenerator.Generate(jobFile.JobFor(file)), warnings);
    }

    private void SaveBoth(string file, string cmd, UpdateWarnings warnings)
    {
        var target = Path.ChangeExtension(file, ".cmd");
        try
        {
            // 設定ファイルだけが新しくならないよう、保存する前に確かめる
            if (cmdFiles.IsInUse(target))
            {
                dialogs.ShowError($"cmdが実行中か、ほかで開かれているため、更新できません。設定ファイルも保存していません。\n終わってから、もう一度更新してください。\n{target}");
                return;
            }
            var old = cmdFiles.Read(target);
            if (!Confirm(target, old, cmd, warnings) || !jobFile.SaveTo(file)) return;
            var backup = Replace(target, old, cmd);
            notice.Show(old == cmd ? "設定ファイルを保存しました。cmdに変わるところはありません"
                : $"設定ファイルを保存し、cmdを更新しました: {Path.GetFileName(target)}{BackupNote(backup)}");
        }
        catch (Exception ex) when (ex.IsFileError)
        {
            dialogs.ShowError($"cmdを更新できませんでした。\n{ex.Message}");
        }
    }

    /// <summary>変わる行と注意点を1つの画面で見せる。cmdが変わらないときと、注意点なしで新しく作るときは尋ねない。</summary>
    private bool Confirm(string target, string? old, string cmd, UpdateWarnings warnings)
    {
        if (old == cmd || (old == null && warnings.Lines.Count == 0)) return true;
        var handmade = old != null && !CmdGenerator.IsGenerated(old);
        var message = old == null ? "新しいcmdを作ります。"
            : handmade ? "このツールで作ったものではないcmdを上書きします。元のcmdは控えを残します。"
            : "cmdを次のように更新します。";
        var changes = old == null ? [] : TextDiff.Changes(old, cmd);
        return dialogs.ConfirmUpdate($"{message}\n{target}", warnings.Lines, changes, careful: handmade || warnings.Careful);
    }

    /// <summary>前の版の控えを残してから書く。手書きのcmdの控えは、次の更新でも消さない。</summary>
    /// <returns>控えのファイル。前の版が無いか、変わらなければ null。</returns>
    private string? Replace(string target, string? old, string cmd)
    {
        if (old == cmd) return null;
        var backup = old == null ? null : cmdFiles.Backup(target, keepForever: !CmdGenerator.IsGenerated(old));
        cmdFiles.Write(target, cmd);
        return backup;
    }

    private static string BackupNote(string? backup) => backup == null ? "" : $"  (前の版: {Path.GetFileName(backup)})";
}
