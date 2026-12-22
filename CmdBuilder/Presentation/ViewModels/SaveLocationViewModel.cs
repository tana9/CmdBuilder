using System.IO;

using CmdBuilder.Application;
using CmdBuilder.Domain;

using CommunityToolkit.Mvvm.ComponentModel;

namespace CmdBuilder.Presentation.ViewModels;

/// <param name="Exists">すでにあるファイルか。</param>
public sealed record SaveLocation(string File, bool Exists);

/// <summary>設定ファイルの場所の入力欄。いつも見せて、今のファイルの場所を示す。</summary>
public sealed partial class SaveLocationViewModel(IFileSystem files) : ObservableObject
{
    private const string EmptyHint = "新しく作る場所か、今あるファイルを入力します。フォルダーのドロップもできます。空のままなら、保存するときに尋ねます";
    private const string ClearedHint = "新しく作る場所か、開くファイルを入力します。Escで元に戻ります";

    /// <summary>決まっている場所。まだなければ空。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEdited), nameof(IsSettled), nameof(IsUnsettled), nameof(Hint))]
    private partial string Current { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEdited), nameof(IsSettled), nameof(IsUnsettled), nameof(Hint))]
    public partial string Input { get; set; } = "";

    /// <summary>決まっている場所から書き換えたか。</summary>
    public bool IsEdited => Text != Current;

    /// <summary>場所が決まっていて、書き換えの途中でもないか。</summary>
    public bool IsSettled => Current != "" && !IsEdited;
    public bool IsUnsettled => !IsSettled;
    /// <summary>入力の誤り。なければ空。</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(Hint))]
    public partial string Error { get; private set; } = "";

    public bool HasError => Error != "";

    /// <summary>欄の下に出す、誤りか説明。</summary>
    public string Hint => HasError ? Error
        : NewName is { Length: > 0 } name ? $"新しい名前なら、保存すると同じ場所に {name}.toml と {name}.cmd ができます"
        : Current == "" ? EmptyHint : ClearedHint;

    // 「v1.2」の .2 は拡張子ではない
    private string NewName => FileNames.IsJob(Text) || FileNames.IsCmd(Text) ? Path.GetFileNameWithoutExtension(Text) : Path.GetFileName(Text);

    public bool IsEmpty => Text == "";

    // エクスプローラーの「パスのコピー」は " で囲まれている
    private string Text => Input.Trim().Trim('"').Trim();

    /// <summary>続きを入力できるよう、画面が入力欄に移る合図。</summary>
    public event EventHandler? FocusRequested;

    partial void OnInputChanged(string value) => Error = "";

    /// <summary>決まっている場所を示す。</summary>
    public void Show(string file)
    {
        Current = file;
        Reset();
    }

    /// <summary>入力をやめて、決まっている場所に戻す。</summary>
    public void Reset() => (Input, Error) = (Current, "");

    /// <summary>この内容から続けて入力してもらう。</summary>
    public void Ask(string input)
    {
        (Input, Error) = (input, "");
        FocusRequested?.Invoke(this, EventArgs.Empty);
    }
    /// <summary>入力した場所を調べる。応答しない共有フォルダーで画面が固まらないよう、裏で調べる。</summary>
    /// <returns>使えない場所か、調べている間に入力が変わったら null。</returns>
    public async Task<SaveLocation?> ReadAsync()
    {
        var (input, text) = (Input, Text);
        var (location, error) = await Task.Run(() => Find(text));
        if (Input != input) return null;
        Error = error;
        return location;
    }

    private (SaveLocation? Location, string Error) Find(string text)
    {
        if (!WinPath.IsRooted(text)) return (null, @"C:\ や \\ で始まる場所を入力してください");
        var file = WinPath.Combine("", text);
        if (text.EndsWith('\\') || text.EndsWith('/') || files.DirectoryExists(file)) return (null, "フォルダーに続けて、ファイル名を入力してください");
        if (Path.GetFileName(file).IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return (null, "ファイル名に使えない文字があります");
        if (FileNames.IsCmd(file))
        {
            if (files.FileExists(file)) return (new(file, true), "");
            file = Path.ChangeExtension(file, ".toml");
        }
        if (!FileNames.IsJob(file)) file += ".toml";
        if (files.FileExists(file)) return (new(file, true), "");
        var folder = WinPath.Directory(file);
        return files.DirectoryExists(folder) ? (new(file, false), "") : (null, $"フォルダーがありません: {folder}");
    }
}
