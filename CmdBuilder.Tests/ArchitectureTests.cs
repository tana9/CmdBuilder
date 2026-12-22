using Mono.Cecil;

using NetArchTest.Rules;

using Xunit;

namespace CmdBuilder.Tests;

/// <summary>層の依存の向きを守る。破ると、違反したクラスの名前を出して失敗する。</summary>
public class ArchitectureTests
{
    private const string Domain = "CmdBuilder.Domain";
    private const string Generation = "CmdBuilder.Domain.Generation";
    private const string Importing = "CmdBuilder.Domain.Importing";
    private const string Application = "CmdBuilder.Application";
    private const string Infrastructure = "CmdBuilder.Infrastructure";
    private const string Presentation = "CmdBuilder.Presentation";
    private const string Services = "CmdBuilder.Presentation.Services";
    private const string ViewModels = "CmdBuilder.Presentation.ViewModels";
    private const string Views = "CmdBuilder.Presentation.Views";
    private const string Dialogs = "CmdBuilder.Presentation.Dialogs";
    private const string Behaviors = "CmdBuilder.Presentation.Behaviors";

    private static readonly string[] Wpf = ["System.Windows", "Microsoft.Win32"];
    private static readonly string[] UiLibraries = ["CommunityToolkit", "GongSolutions", "ICSharpCode", "Microsoft.Xaml.Behaviors"];
    private static readonly string[] SideEffects =
        ["System.IO.File", "System.IO.FileInfo", "System.IO.Directory", "System.IO.DirectoryInfo", "System.IO.FileStream", "System.Diagnostics.Process"];

    private static PredicateList In(string name) => Types.InAssembly(typeof(App).Assembly).That().ResideInNamespace(name);

    private static void AssertNoDependency(PredicateList types, params string[] forbidden)
    {
        Assert.NotEmpty(types.GetTypes()); // 名前空間が変わって、何も調べていないのに通るのを防ぐ
        var result = types.ShouldNot().HaveDependencyOnAny(forbidden).GetResult();
        Assert.True(result.IsSuccessful, "依存してはいけないものを使っています: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Domainはほかの層にもWPFにもライブラリにも依存しない()
        => AssertNoDependency(In(Domain), [Application, Infrastructure, Presentation, "Tomlyn", "Microsoft.Extensions", .. Wpf, .. UiLibraries]);

    [Fact]
    public void Domainはファイルやプロセスに触れない() => AssertNoDependency(In(Domain), SideEffects);

    [Fact]
    public void Domainの中では生成と読み取りが互いに依存しない()
    {
        AssertNoDependency(In(Generation), Importing);
        AssertNoDependency(In(Importing), Generation);
        AssertNoDependency(In(Domain).And().DoNotResideInNamespace(Generation).And().DoNotResideInNamespace(Importing), Generation, Importing);
    }

    [Fact]
    public void Applicationが依存する層はDomainだけ()
        => AssertNoDependency(In(Application), [Infrastructure, Presentation, "Tomlyn", "Microsoft.Extensions", .. Wpf, .. UiLibraries, .. SideEffects]);

    [Fact]
    public void Infrastructureは画面に依存しない()
        => AssertNoDependency(In(Infrastructure), [Presentation, "Microsoft.Extensions", .. Wpf, .. UiLibraries]);

    [Fact]
    public void Presentationは実装でなくインターフェースを通して使う()
        => AssertNoDependency(In(Presentation), [Infrastructure, "Tomlyn", "Microsoft.Extensions", .. SideEffects]);

    [Fact]
    public void ViewModelは画面の部品に依存しない()
    {
        string[] parts = [Views, Behaviors, "System.Windows.Controls", "System.Windows.Window", "System.Windows.MessageBox", "System.Windows.Clipboard",
            "System.Windows.UIElement", "System.Windows.FrameworkElement", "System.Windows.Media", "System.Windows.Input.Keyboard", "Microsoft.Win32",
            "Microsoft.Xaml.Behaviors", "GongSolutions", "ICSharpCode", $"{Services}.ClipboardService"];
        AssertNoDependency(In(ViewModels), [Dialogs, .. parts]);
        AssertNoDependency(In(Dialogs).And().HaveNameEndingWith("ViewModel"), [$"{Dialogs}.DialogService", .. parts]);
    }

    [Fact]
    public void ServicesはViewModelにもViewにも依存しない() => AssertNoDependency(In(Services), ViewModels, Views, Dialogs, Behaviors);

    [Fact]
    public void ViewはViewModelを通して操作する() => AssertNoDependency(In(Views), Domain, Application, Services, Dialogs);

    [Fact]
    public void Dialogsはメイン画面に依存しない() => AssertNoDependency(In(Dialogs), ViewModels, Views, Application);

    [Fact]
    public void Behaviorsはこのアプリのほかの部分に依存しない()
        => AssertNoDependency(In(Behaviors), Domain, Application, Infrastructure, Services, ViewModels, Views, Dialogs);

    [Fact]
    public void 画面のコードビハインドに処理を置かない()
    {
        var windows = In(Presentation).And().Inherit(typeof(System.Windows.Window));
        Assert.NotEmpty(windows.GetTypes());
        var result = windows.Should().MeetCustomRule(new OnlyConstructor()).GetResult();
        Assert.True(result.IsSuccessful, "コードビハインドに処理があります: " + string.Join(", ", result.FailingTypeNames ?? []));
    }

    /// <summary>コンストラクターと、XAMLから作られるもののほかに、メソッドもラムダ式もない。</summary>
    private sealed class OnlyConstructor : ICustomRule
    {
        private static readonly string[] Generated = ["InitializeComponent", "System.Windows.Markup.IComponentConnector.Connect", "_CreateDelegate"];

        public bool MeetsRule(TypeDefinition type)
            => type.NestedTypes.Count == 0 && type.Methods.All(m => m.IsConstructor || Generated.Contains(m.Name));
    }

    [Fact]
    public void 実装を組み合わせるのはAppだけ()
    {
        var users = Types.InAssembly(typeof(App).Assembly).That().DoNotResideInNamespace(Infrastructure)
            .And().HaveDependencyOnAny(Infrastructure, "Microsoft.Extensions.DependencyInjection").GetTypes();
        Assert.Equal([typeof(App).FullName], users.Select(t => t.FullName));
    }
}
