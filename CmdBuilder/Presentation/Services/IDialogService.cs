using CmdBuilder.Domain;

namespace CmdBuilder.Presentation.Services;

/// <summary>落としたcmdの使い道。</summary>
public enum CmdUse { OpenJob, Read, AddLine }

public interface IDialogService
{
    /// <summary>確認画面やファイルの選択画面を出しているか。</summary>
    bool IsOpen { get; }

    void ShowInfo(string message);
    void ShowError(string message);

    /// <param name="yes">true を返すボタンの文字。</param>
    /// <param name="no">false を返すボタンの文字。閉じたときも false。</param>
    bool Ask(string message, string yes = "続ける", string no = "キャンセル");

    /// <summary>変更を保存するか。取り消しなら null。</summary>
    bool? AskSave();

    /// <summary>新しい場所のジョブに、今の内容をコピーするなら true、空から始めるなら false、やめるなら null。</summary>
    bool? AskCopy(string file);

    /// <summary>落としたcmdをどう使うか。やめるなら null。</summary>
    /// <param name="job">対になる設定ファイル。無ければ null で、選択肢に出さない。</param>
    CmdUse? AskCmdUse(string cmd, string? job);

    /// <summary>注意点と変わる行を1つの画面で見せて、更新してよいかを尋ねる。</summary>
    /// <param name="changes">新しく作るなら空。</param>
    /// <param name="careful">うっかり進まないよう、最初は取り消す側を選んでおく。</param>
    bool ConfirmUpdate(string message, IReadOnlyList<string> warnings, IReadOnlyList<DiffLine> changes, bool careful);

    /// <summary>控えから復元するなら true、捨てるなら false、あとで決めるなら null。</summary>
    bool? AskRestore(string message);

    /// <summary>ログの出力先を尋ねる。やめるなら null。</summary>
    /// <param name="cmdFolder">相対パスの基準になる、cmdのフォルダー。まだ決まっていなければ null。</param>
    string? AskLogDir(string current, string? cmdFolder);

    string? OpenJob();
    string? SaveJob(string fileName, string directory);

    /// <summary>設定ファイルを作る場所を選ぶ。今あるファイルも選べるので、上書きするかは尋ねない。</summary>
    string? ChooseJobLocation(string fileName, string directory);

    string? OpenExe();
}
