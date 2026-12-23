namespace CmdBuilder.Domain;

public enum OnError { Stop, Continue }

/// <summary>1行分の定義。実行ファイルを指定しなければ、コメント行になる。</summary>
public sealed class Step
{
    /// <summary>
    /// 実行する行か。名前だけの行はコメントとみなす。
    /// 実行ファイルが空でもほかの設定があれば、指定し忘れに気づけるよう、実行する行として扱う。
    /// </summary>
    public bool IsExe => Path.Trim() != "" || HasSettings || Name.Trim() == "";

    /// <summary>足しただけで、まだ何も入力していない行か。</summary>
    public bool IsBlank => Path.Trim() == "" && !HasSettings && Name.Trim() == "";

    private bool HasSettings => Args.Trim() != "" || TestArgs.Trim() != "" || WorkDir.Trim() != "" || OnError != OnError.Continue;

    /// <summary>手書きのcmdから読み取れず、コメントとして残した行の印。</summary>
    public const string UnreadMark = "【要確認】";

    /// <summary>読み取れずに残っている行か。このままでは実行されない。</summary>
    public bool IsUnread => !IsExe && Name.StartsWith(UnreadMark);

    /// <summary>名前。何行でも書ける。2行目からは、何をする処理か、なぜ無効にしたかなどの補足で、実行には影響しない。</summary>
    public string Name { get; set; } = "";

    /// <summary>名前の最初の行。どのステップかを表す見出しに使う。</summary>
    public string Title => Lines.FirstOrDefault("");

    /// <summary>名前の2行目からの補足。</summary>
    public IEnumerable<string> Notes => Lines.Skip(1);

    private IEnumerable<string> Lines => Name.ReplaceLineEndings("\n").Split('\n').Select(line => line.Trim()).Where(line => line != "");

    /// <summary>net や copy のような、Windowsのコマンドを動かす行か。</summary>
    public bool IsCommand => ShellCommand.IsName(Path);

    /// <summary>exeの場所。絶対パスか、cmdのフォルダーからの相対パス。Windowsのコマンドなら、その名前。</summary>
    public string Path { get; set; } = "";
    public string Args { get; set; } = "";

    /// <summary>テスト用の引数。空なら引数なしでテストする。</summary>
    public string TestArgs { get; set; } = "";

    /// <summary>作業フォルダー。空ならexeのあるフォルダーで、Windowsのコマンドならcmdのフォルダー。相対パスはcmdのフォルダーが基準。</summary>
    public string WorkDir { get; set; } = "";
    public string EffectiveWorkDir => WorkDir.Trim() is { Length: > 0 } dir ? dir : WinPath.Directory(Path.Trim());

    /// <summary>失敗したとき、つまり終了コードが0以外だったときの動き。次へ進んだときも、cmdは最後に失敗の終了コードを返す。</summary>
    public OnError OnError { get; set; } = OnError.Continue;
    public bool Enabled { get; set; } = true;
}
