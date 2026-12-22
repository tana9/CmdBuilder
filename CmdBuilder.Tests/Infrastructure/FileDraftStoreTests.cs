using CmdBuilder.Application;
using CmdBuilder.Infrastructure;

using Xunit;

namespace CmdBuilder.Tests.Infrastructure;

public class FileDraftStoreTests
{
    [Fact]
    public void 動いている画面の控えは残り物とみなさず終わったら見つける()
    {
        var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            using var next = new FileDraftStore(dir);
            Assert.Empty(next.FindAbandoned());

            var crashed = new FileDraftStore(dir);
            crashed.Save(new("古い", null));
            crashed.Save(new("内容", @"D:\サンプル.toml"));
            Assert.Empty(next.FindAbandoned());
            crashed.Dispose(); // Windowsがハンドルを閉じるのと同じ
            File.WriteAllText(Path.Combine(dir, "broken.json"), "{");

            var found = Assert.Single(next.FindAbandoned());
            Assert.Equal(new Draft("内容", @"D:\サンプル.toml"), found.Draft);
            next.Discard(found.Id);
            Assert.Empty(next.FindAbandoned());

            next.Save(new("自分の", null));
            next.Clear();
            Assert.Equal(["broken.json"], Directory.GetFiles(dir, "*.json").Select(Path.GetFileName));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void 控えのファイルは同じ場所に作り手書きの控えは上書きしない()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var store = new CmdFileStore();
            var cmd = Path.Combine(dir, "サンプル.cmd");
            foreach (var text in new[] { "一", "二" })
            {
                store.Write(cmd, text);
                store.Backup(cmd, keepForever: false);
                store.Backup(cmd, keepForever: true);
            }
            Assert.Equal("二", store.Read(cmd + ".bak"));
            Assert.Equal("一", store.Read(cmd + ".original.bak"));
            Assert.Equal("二", store.Read(cmd + ".original2.bak"));
        }
        finally { Directory.Delete(dir, true); }
    }
}
