#if DEBUG
using System.IO;
#endif
using System.Windows;

using CmdBuilder.Application;
using CmdBuilder.Infrastructure;
using CmdBuilder.Presentation.Dialogs;
using CmdBuilder.Presentation.Services;
using CmdBuilder.Presentation.ViewModels;
using CmdBuilder.Presentation.Views;

using Microsoft.Extensions.DependencyInjection;

namespace CmdBuilder;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _services;

#if DEBUG
    /// <summary>デバッグ起動で開くジョブ。</summary>
    public static string SampleJob { get; } = Path.Combine(AppContext.BaseDirectory, "Samples", "サンプル.toml");
#endif

    /// <summary>各層の実装はここだけで組み合わせる。画面は1つなので、すべてsingletonにする。</summary>
    /// <param name="replace">テストなどで差し替える登録。</param>
    public static ServiceProvider CreateServices(Action<IServiceCollection>? replace = null)
    {
        var services = new ServiceCollection()
            .AddSingleton<IJobStore, TomlJobStore>()
            .AddSingleton<ICmdFileStore, CmdFileStore>()
            .AddSingleton<IFileSystem, WindowsFileSystem>()
            .AddSingleton<ITestRunner, CmdTestRunner>()
            .AddSingleton<IFolderOpener, ExplorerFolderOpener>()
            .AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(UserFolder.Settings))
            .AddSingleton<IDraftStore>(_ => new FileDraftStore(UserFolder.Drafts))
            .AddSingleton<IErrorLog>(_ => new FileErrorLog(UserFolder.ErrorLog))
            .AddSingleton<JobSession>()
            .AddSingleton<PathConverter>()
            .AddSingleton<JobInspector>()
            .AddSingleton<CmdImporter>()
            .AddSingleton<JobLocator>()
            .AddSingleton<IDialogService, DialogService>()
            .AddSingleton<IClipboardService, ClipboardService>()
            .AddSingleton<ThemeGuard>()
            .AddSingleton<ErrorReporter>()
            .AddSingleton<NoticeViewModel>()
            .AddSingleton<DraftViewModel>()
            .AddSingleton<TestProgressViewModel>()
            .AddSingleton<JobEditorViewModel>()
            .AddSingleton<StepListViewModel>()
            .AddSingleton<PathStyleViewModel>()
            .AddSingleton<CmdImportViewModel>()
            .AddSingleton<RecentFilesViewModel>()
            .AddSingleton<SaveLocationViewModel>()
            .AddSingleton<JobFileViewModel>()
            .AddSingleton<JobFolderViewModel>()
            .AddSingleton<OutsideChangeViewModel>()
            .AddSingleton<IssueDialogs>()
            .AddSingleton<CmdOutputViewModel>()
            .AddSingleton<LogFolderViewModel>()
            .AddSingleton<ReviewViewModel>()
            .AddSingleton<TestRunViewModel>()
            .AddSingleton<WindowPlacementViewModel>()
            .AddSingleton<MainViewModel>()
            .AddSingleton<MainWindow>();
        replace?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _services = CreateServices();
        _services.GetRequiredService<MainWindow>().Show();
        _services.GetRequiredService<ThemeGuard>().Attach(Dispatcher); // ErrorReporter より先に見る
        // 控えを残したまま終わるよう、閉じるときの確認は通さない
        _services.GetRequiredService<ErrorReporter>().Attach(Dispatcher, () => Environment.Exit(1));
#if DEBUG
        // 控えを復元したときは、そちらを残す
        _services.GetRequiredService<JobFileViewModel>().Open(SampleJob);
#endif
        _services.GetRequiredService<DraftViewModel>().OfferRestore();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
