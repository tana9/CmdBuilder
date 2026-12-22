using CmdBuilder.Domain;

namespace CmdBuilder.Tests.Domain;

public class WinPathTests
{
    [TestCase(@"\\sv\share\jobs", @"\\sv\share\jobs\a.exe", "a.exe")]
    [TestCase(@"\\sv\share\jobs", @"\\SV\Share\bin\a.exe", @"..\bin\a.exe")]
    [TestCase(@"\\sv\share", @"\\sv\share\bin\a.exe", @"bin\a.exe")]
    [TestCase(@"\\sv\share\jobs", @"\\sv\other\a.exe", null)]
    [TestCase(@"\\sv\share\jobs", @"D:\a.exe", null)]
    [TestCase(@"D:\jobs", @"D:\jobs\bin\a.exe", @"bin\a.exe")]
    [TestCase(@"D:\jobs", @"D:\jobs2\a.exe", null)]
    [TestCase(@"D:\jobs", @"D:\bin\a.exe", null)]
    [TestCase(@"D:\jobs", @"D:\jobs", ".")]
    [TestCase(@"D:\jobs", @"D:\jobs\100%\a.exe", @"100%\a.exe")]
    [TestCase(@"D:\jobs", @"D:\jobs\%BIN%\a.exe", null)] // 変数と見分けられない
    public void 一緒に動かせる場所だけを相対パスにする(string folder, string path, string? expected)
    {
        Assert.That(WinPath.Relative(folder, path), Is.EqualTo(expected));
        if (expected != null) Assert.That(WinPath.Combine(folder, expected), Is.EqualTo(path).IgnoreCase);
    }

    [TestCase(@"\\sv\share\jobs", @"..\..\bin\a.exe", @"\\sv\share\bin\a.exe")]
    [TestCase(@"D:\jobs", @"..\..\bin\a.exe", @"D:\bin\a.exe")]
    public void 共有やドライブの一番上より上には行かない(string folder, string path, string expected)
    {
        Assert.That(WinPath.Combine(folder, path), Is.EqualTo(expected));
        Assert.That(Path.GetFullPath(Path.Combine(folder, path)), Is.EqualTo(expected)); // Windowsと同じ
    }
}
