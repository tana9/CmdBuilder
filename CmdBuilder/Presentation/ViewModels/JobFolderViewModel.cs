using CmdBuilder.Application;
using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>設定ファイルのあるフォルダーを開く。</summary>
public sealed partial class JobFolderViewModel(JobSession session, IFileSystem files, IFolderOpener folders, IDialogService dialogs)
{
    [RelayCommand]
    private async Task Open()
    {
        if (session is not { File: { } file, FileFolder: { } folder })
        {
            dialogs.ShowError("設定ファイルの場所が、まだ決まっていません。先に保存してください。");
            return;
        }
        var (hasFile, hasFolder) = await Task.Run(() => (files.FileExists(file), files.DirectoryExists(folder)));
        if (hasFile) folders.Select(file);
        else if (hasFolder) folders.Open(folder); // 場所を決めただけで、まだ保存していない
        else dialogs.ShowError($"フォルダーが見つかりません。\n{folder}");
    }
}
