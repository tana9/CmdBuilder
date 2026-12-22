using CmdBuilder.Domain;

using Xunit;

namespace CmdBuilder.Tests.Domain;

public class WinPathTests
{
    [Theory]
    [InlineData(@"\\sv\share\jobs", @"\\sv\share\jobs\a.exe", "a.exe")]
    [InlineData(@"\\sv\share\jobs", @"\\SV\Share\bin\a.exe", @"..\bin\a.exe")]
    [InlineData(@"\\sv\share", @"\\sv\share\bin\a.exe", @"bin\a.exe")]
    [InlineData(@"\\sv\share\jobs", @"\\sv\other\a.exe", null)]
    [InlineData(@"\\sv\share\jobs", @"D:\a.exe", null)]
    [InlineData(@"D:\jobs", @"D:\jobs\bin\a.exe", @"bin\a.exe")]
    [InlineData(@"D:\jobs", @"D:\jobs2\a.exe", null)]
    [InlineData(@"D:\jobs", @"D:\bin\a.exe", null)]
    [InlineData(@"D:\jobs", @"D:\jobs", ".")]
    [InlineData(@"D:\jobs", @"D:\jobs\100%\a.exe", @"100%\a.exe")]
    [InlineData(@"D:\jobs", @"D:\jobs\%BIN%\a.exe", null)] // 変数と見分けられない
    public void 一緒に動かせる場所だけを相対パスにする(string folder, string path, string? expected)
    {
        Assert.Equal(expected, WinPath.Relative(folder, path));
        if (expected != null) Assert.Equal(path, WinPath.Combine(folder, expected), ignoreCase: true);
    }

    [Theory]
    [InlineData(@"\\sv\share\jobs", @"..\..\bin\a.exe", @"\\sv\share\bin\a.exe")]
    [InlineData(@"D:\jobs", @"..\..\bin\a.exe", @"D:\bin\a.exe")]
    public void 共有やドライブの一番上より上には行かない(string folder, string path, string expected)
    {
        Assert.Equal(expected, WinPath.Combine(folder, path));
        Assert.Equal(expected, Path.GetFullPath(Path.Combine(folder, path))); // Windowsと同じ
    }
}
