using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Infrastructure;
using CmdBuilder.Presentation.ViewModels;

using Microsoft.Extensions.DependencyInjection;

namespace CmdBuilder.Tests.Presentation;

public class AppTests
{
    // 登録漏れは起動時の例外になるため、ここで見つける
    [WpfFact]
    public void DIの登録がそろっている()
    {
        using var services = App.CreateServices();
        Assert.Equal("無題 - CmdBuilder", services.GetRequiredService<MainViewModel>().File.Title);
    }

#if DEBUG
    [Fact]
    public async Task デバッグ起動で開くサンプルに問題がない()
    {
        var session = new JobSession(new TomlJobStore());
        var job = session.Open(App.SampleJob);
        var issues = await new JobInspector(new WindowsFileSystem(), session).CheckAsync(job);
        Assert.Contains(job.Steps, s => !s.Enabled);
        Assert.Empty(issues); // 実行ファイルもそろっている
    }
#endif
}
