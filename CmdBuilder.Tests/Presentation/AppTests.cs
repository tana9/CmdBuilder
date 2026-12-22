using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Infrastructure;
using CmdBuilder.Presentation.ViewModels;

using Microsoft.Extensions.DependencyInjection;

namespace CmdBuilder.Tests.Presentation;

public class AppTests
{
    // 登録漏れは起動時の例外になるため、ここで見つける
    [Test, Wpf]
    public void DIの登録がそろっている()
    {
        using var services = App.CreateServices();
        Assert.That(services.GetRequiredService<MainViewModel>().File.Title, Is.EqualTo("無題 - CmdBuilder"));
    }

#if DEBUG
    [Test]
    public async Task デバッグ起動で開くサンプルに問題がない()
    {
        var session = new JobSession(new TomlJobStore());
        var job = session.Open(App.SampleJob);
        var issues = await new JobInspector(new WindowsFileSystem(), session).CheckAsync(job);
        Assert.That(job.Steps, Has.Some.Matches<Step>(s => s is { Enabled: false }));
        Assert.That(issues, Is.Empty); // 実行ファイルもそろっている
    }
#endif
}
