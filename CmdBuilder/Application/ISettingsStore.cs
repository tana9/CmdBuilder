namespace CmdBuilder.Application;

public sealed record WindowBounds(double Left, double Top, double Width, double Height, bool Maximized);

/// <summary>使う人ごとに覚えておくこと。</summary>
public sealed record UserSettings
{
    public WindowBounds? Window { get; init; }

    /// <summary>最近使った設定ファイル。新しい順。</summary>
    public IReadOnlyList<string> RecentFiles { get; init; } = [];
}

public interface ISettingsStore
{
    /// <summary>まだ無いか、読めなければ初期値。</summary>
    UserSettings Load();

    /// <summary>保存できなくても、本来の作業は止めない。</summary>
    void Save(UserSettings settings);
}
