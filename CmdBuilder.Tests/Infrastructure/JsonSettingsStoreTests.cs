using CmdBuilder.Application;
using CmdBuilder.Infrastructure;

namespace CmdBuilder.Tests.Infrastructure;

public class JsonSettingsStoreTests
{
    [Test]
    public void 保存した設定を読み直せて壊れていれば初期値になる()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var file = Path.Combine(dir, "sub", "settings.json");
        var store = new JsonSettingsStore(file);
        Assert.That(store.Load().Window, Is.Null);

        var window = new WindowBounds(-10, 20.5, 900, 600, true);
        store.Save(new UserSettings { Window = window, RecentFiles = [@"D:\サンプル.toml"] });
        Assert.That(store.Load().Window, Is.EqualTo(window));
        Assert.That(store.Load().RecentFiles, Is.EqualTo([@"D:\サンプル.toml"]));

        foreach (var broken in new[] { "{", "null", "{\"RecentFiles\":null}" })
        {
            File.WriteAllText(file, broken);
            Assert.That(store.Load().RecentFiles, Is.Empty);
        }
    }
}
