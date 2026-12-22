using CmdBuilder.Application;
using CmdBuilder.Infrastructure;

namespace CmdBuilder.Tests.Infrastructure;

public class FileDraftStoreTests
{
    [Test]
    public void 動いている画面の控えは残り物とみなさず終わったら見つける()
    {
        using var temp = new TempFolder();
        var dir = Path.Combine(temp.Path, "drafts"); // まだないフォルダー
        using var next = new FileDraftStore(dir);
        Assert.That(next.FindAbandoned(), Is.Empty);

        var crashed = new FileDraftStore(dir);
        crashed.Save(new("古い", null));
        crashed.Save(new("内容", @"D:\サンプル.toml"));
        Assert.That(next.FindAbandoned(), Is.Empty);
        crashed.Dispose(); // Windowsがハンドルを閉じるのと同じ
        File.WriteAllText(Path.Combine(dir, "broken.json"), "{");

        var found = next.FindAbandoned().Single();
        Assert.That(found.Draft, Is.EqualTo(new Draft("内容", @"D:\サンプル.toml")));
        next.Discard(found.Id);
        Assert.That(next.FindAbandoned(), Is.Empty);

        next.Save(new("自分の", null));
        next.Clear();
        Assert.That(Directory.GetFiles(dir, "*.json").Select(Path.GetFileName), Is.EqualTo(["broken.json"]));
    }

    [Test]
    public void 控えのファイルは同じ場所に作り手書きの控えは上書きしない()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var store = new CmdFileStore();
        var cmd = Path.Combine(dir, "サンプル.cmd");
        foreach (var text in new[] { "一", "二" })
        {
            store.Write(cmd, text);
            store.Backup(cmd, keepForever: false);
            store.Backup(cmd, keepForever: true);
        }
        Assert.That(store.Read(cmd + ".bak"), Is.EqualTo("二"));
        Assert.That(store.Read(cmd + ".original.bak"), Is.EqualTo("一"));
        Assert.That(store.Read(cmd + ".original2.bak"), Is.EqualTo("二"));
    }
}
