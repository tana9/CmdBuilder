namespace CmdBuilder.Tests;

/// <summary>テストのあいだだけ使うフォルダー。終わると中身ごと消す。</summary>
internal sealed class TempFolder(string? prefix = null) : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory(prefix).FullName;

    public void Dispose() => Directory.Delete(Path, true);
}
