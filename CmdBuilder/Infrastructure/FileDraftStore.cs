using System.IO;
using System.Text.Json;

using CmdBuilder.Application;

namespace CmdBuilder.Infrastructure;

/// <summary>画面ごとに控えを1つ持つ。動いている間は .lock を開いたままにし、ほかの画面の控えと見分ける。</summary>
public sealed class FileDraftStore(string folder) : IDraftStore, IDisposable
{
    private readonly string _id = Guid.NewGuid().ToString("N");
    private FileStream? _lock;

    public void Save(Draft draft) => Try(() =>
    {
        Directory.CreateDirectory(folder);
        // 異常終了しても、Windowsがハンドルを閉じるときに .lock も消える
        _lock ??= new FileStream(LockOf(_id), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        // 書いている途中で落ちても前の控えが残るよう、別名で書いてから置き換える
        var temp = FileOf(_id) + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(draft));
        File.Move(temp, FileOf(_id), overwrite: true);
    });

    public void Clear() => Discard(_id);

    public void Discard(string id) => Try(() =>
    {
        if (Directory.Exists(folder)) File.Delete(FileOf(id));
    });

    public IReadOnlyList<AbandonedDraft> FindAbandoned()
    {
        List<AbandonedDraft> found = [];
        Try(() =>
        {
            if (!Directory.Exists(folder)) return;
            foreach (var file in Directory.GetFiles(folder, "*.json"))
                if (Read(file) is { } draft) found.Add(draft);
        });
        return [.. found.OrderByDescending(d => d.SavedAt)];
    }

    private AbandonedDraft? Read(string file)
    {
        var id = Path.GetFileNameWithoutExtension(file);
        if (id == _id || IsInUse(id)) return null;
        try
        {
            return JsonSerializer.Deserialize<Draft>(File.ReadAllText(file)) is { Text: not null } draft
                ? new(id, draft, File.GetLastWriteTime(file)) : null;
        }
        catch (Exception ex) when (ex.IsFileError || ex is JsonException) { return null; }
    }

    private bool IsInUse(string id)
    {
        try { File.Delete(LockOf(id)); return false; } // 停電などで残った .lock は消せる
        catch (Exception ex) when (ex.IsFileError) { return true; }
    }

    public void Dispose() => _lock?.Dispose();

    private string FileOf(string id) => Path.Combine(folder, id + ".json");
    private string LockOf(string id) => Path.Combine(folder, id + ".lock");

    private static void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex.IsFileError) { }
    }
}
