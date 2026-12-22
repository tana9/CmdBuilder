using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Domain.Generation;
using CmdBuilder.Presentation.Services;
using CmdBuilder.Presentation.ViewModels;

using Microsoft.Extensions.DependencyInjection;

namespace CmdBuilder.Tests.Presentation;

public class MainViewModelTests
{
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeFiles _files = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly FakeSettings _settings = new();
    private readonly FakeFolders _folders = new();
    private readonly FakeDrafts _drafts = new();

    private MainViewModel Create(FakeRunner? runner = null, params string[] exes)
    {
        var vm = App.CreateServices(services => services
            .AddSingleton<IFileSystem>(_files)
            .AddSingleton<ICmdFileStore>(_files)
            .AddSingleton<ITestRunner>(runner ?? new FakeRunner())
            .AddSingleton<IDialogService>(_dialogs)
            .AddSingleton<ISettingsStore>(_settings)
            .AddSingleton<IFolderOpener>(_folders)
            .AddSingleton<IDraftStore>(_drafts)
            .AddSingleton<IErrorLog>(new FakeErrorLog())
            .AddSingleton<IClipboardService>(_clipboard)).GetRequiredService<MainViewModel>();
        vm.Steps.AddRunnableFiles(exes, 0);
        return vm;
    }

    private static void AddComment(MainViewModel vm)
    {
        vm.Steps.AddRowCommand.Execute(null);
        vm.Editor.SelectedStep!.Name = "コメント";
    }

    private static string Names(MainViewModel vm) => string.Concat(vm.Editor.Job.Steps.Select(s => s.Name));

    [Test, Wpf]
    public void 追加と並べ替えと削除で選択がついてくる()
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        Assert.That(Names(vm), Is.EqualTo("abc"));
        Assert.That(vm.Editor.SelectedStep!.Name, Is.EqualTo("c"));

        vm.Steps.MoveUpCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("acb"));
        Assert.That(vm.Editor.SelectedStep.Name, Is.EqualTo("c"));

        vm.Steps.Drop([vm.Editor.Job.Steps[0]], 3);
        Assert.That(Names(vm), Is.EqualTo("cba"));
        vm.Steps.Drop([vm.Editor.SelectedStep], 0);
        Assert.That(Names(vm), Is.EqualTo("acb"));

        vm.Steps.DeleteCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("cb"));
        Assert.That(vm.Editor.SelectedStep.Name, Is.EqualTo("c"));
    }

    [Test, Wpf]
    public void 元に戻すとやり直しで内容が戻る()
    {
        var vm = Create(null, @"D:\a.exe");
        vm.Editor.UndoCommand.Execute(null);
        Assert.That(vm.Editor.Job.Steps, Is.Empty);
        Assert.That(vm.Editor.SelectedStep, Is.Null);
        Assert.That(vm.File.Title, Is.EqualTo("無題 - CmdBuilder"));

        vm.Editor.RedoCommand.Execute(null);
        Assert.That(vm.Editor.SelectedStep!.Name, Is.EqualTo("a"));
        Assert.That(vm.File.Title, Is.EqualTo("● 無題 - CmdBuilder"));
    }

    [Test, Wpf]
    public async Task 入力が落ち着くとプレビューと問題に反映する()
    {
        var vm = Create(null, @"D:\a.exe");
        vm.Editor.SelectedStep!.Args = "/x \"abc";
        for (var i = 0; i < 100 && !vm.Review.Issues.Any(x => x.IsError); i++) await Task.Delay(50);
        Assert.That(vm.Review.Preview, Does.Contain("\"%CB_EXE%\" /x"));
        var issue = vm.Review.Issues.Single(x => x.IsError);

        AddComment(vm);
        vm.Review.GoToIssueCommand.Execute(issue);
        Assert.That(vm.Editor.SelectedStep!.Name, Is.EqualTo("a"));
    }

    [TestCase("処理A", "処理A", "", "")]
    [TestCase("処理A\r\n補足1\r\n補足2", "処理A", "補足1", "補足1\n補足2")]
    [TestCase("処理A\r\n", "処理A", "", "")]
    [TestCase("\r\n", "(名前なし)", "", "")]
    public void 名前の1行目を見出しにし2行目からを補足にする(string name, string title, string note, string notes)
    {
        var step = new StepViewModel { Name = name };
        Assert.That((step.Name, step.ListName, step.Note, step.Notes), Is.EqualTo((name, title, note, notes))); // 入力の途中の改行は消さない
    }

    [Test, Wpf]
    public void 落とした場所とファイルの種類で受け取り方を変える()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        _files.Folders = path => path == dir;
        bool Can(DropArea area, params string[] files) => vm.DropCommand.CanExecute(new DroppedFiles(files, area));
        foreach (var area in Enum.GetValues<DropArea>()) Assert.That(Can(area, @"D:\job.toml") && Can(area, dir), Is.True);
        Assert.That((Can(DropArea.Other, "b.exe"), Can(DropArea.Other, "b.cmd")), Is.EqualTo((false, true)));
        Assert.That((Can(DropArea.StepList, "b.exe"), Can(DropArea.StepList, "b.cmd")), Is.EqualTo((false, false))); // 位置が分かる一覧に任せる
        Assert.That((Can(DropArea.ExeFile, "b.exe"), Can(DropArea.ExeFile, "b.cmd"), Can(DropArea.ExeFile, "b.txt")), Is.EqualTo((true, true, false)));
        Assert.That(Can(DropArea.ExeFile, "b.exe", "c.exe"), Is.False);

        vm.DropCommand.Execute(new DroppedFiles([@"D:\b.bat"], DropArea.ExeFile));
        Assert.That(vm.Editor.Job.Steps.Single().Path, Is.EqualTo(@"D:\b.bat"));

        vm.Editor.CanEdit = false; // 実行中
        Assert.That(Can(DropArea.Other, @"D:\job.toml"), Is.False);
    }

    [Test, Wpf]
    public async Task 行を選ぶと生成されるcmdのその部分を示す()
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe");
        vm.Editor.Commit();
        var reveals = 0;
        vm.Review.RevealRequested += (_, _) => reveals++;
        string First() => vm.Review.Preview.Split("\r\n")[vm.Review.SelectedLines!.First];

        vm.Editor.SelectAt(0);
        Assert.That((First(), reveals), Is.EqualTo(("rem [1] a", 1)));
        vm.Editor.SelectedStep!.Args = "/x"; // 編集では、見ている所を動かさない
        vm.Editor.Commit();
        Assert.That(reveals, Is.EqualTo(1));

        vm.Editor.SelectedStep!.Name += "\n補足";
        vm.Editor.SelectAt(1);
        Assert.That((First(), reveals), Is.EqualTo(("rem [2] b", 2)));
        vm.Editor.Commit(); // 前の行が増えて位置がずれたら、見失わないようにする
        Assert.That((First(), reveals), Is.EqualTo(("rem [2] b", 3)));

        AddComment(vm); // 追加した行は、cmdに入ってから示す
        await Until(() => vm.Review.SelectedLines != null && First() == $"rem ■ {vm.Editor.SelectedStep!.Name}".TrimEnd());
        Assert.That(reveals, Is.EqualTo(4));

        vm.Editor.Show(Samples.JobOf(Samples.Exe("x"))); // 開いた直後は、先頭の「処理の流れ」を見せたままにする
        Assert.That((First(), reveals), Is.EqualTo(("rem [1] x", 4)));
        vm.Editor.Show(new Job());
        Assert.That(vm.Review.SelectedLines, Is.Null);
    }

    [Test, Wpf]
    public async Task ファイルの確認を待つ間も分かる問題を先に出す()
    {
        using var answer = new ManualResetEventSlim();
        _files.Exists = _ => { answer.Wait(TimeSpan.FromSeconds(20)); return false; };
        var vm = Create(null, @"D:\a.exe", "b.exe");
        try
        {
            await Until(() => vm.Review.IsChecking);
            Assert.That(vm.Review.IssueSummary, Is.EqualTo("問題 (エラー 1) ファイルを確認中..."));
            Assert.That(vm.Editor.Job.Steps[1].Issues.HasError, Is.True);
            Assert.That(vm.Editor.Job.Steps[0].Issues.HasWarning, Is.False);
        }
        finally { answer.Set(); }
        await Until(() => !vm.Review.IsChecking);
        Assert.That(vm.Review.IssueSummary, Is.EqualTo("問題 (エラー 1・注意 1)"));
        Assert.That((vm.Review.ErrorCount, vm.Review.WarningCount), Is.EqualTo((1, 1)));
        Assert.That(vm.Review.Issues.Select(i => i.Severity), Is.EqualTo([Severity.Error, Severity.Warning])); // 大事なものを上に出す
        Assert.That(vm.Editor.Job.Steps[0].Issues.HasWarning, Is.True);
    }

    [Test, Wpf]
    public async Task 問題を行と入力欄に分けて出し直すと消える()
    {
        var vm = Create(null, @"D:\a.exe");
        var step = vm.Editor.SelectedStep!;
        step.Args = "a&b";
        step.WorkDir = "%X%";
        await Until(() => step.Issues.HasError);
        Assert.That(step.Issues.Args!.IsError, Is.False);
        Assert.That(step.Issues.WorkDir!.IsError, Is.True);
        Assert.That(step.Issues.Path, Is.Null);
        Assert.That(step.Issues.TestArgs, Is.Null); // 空なだけなら印を付けない

        Assert.That(vm.Review.HasIssues, Is.True);
        vm.SelectedTab = 1;
        (step.Args, step.WorkDir) = ("", "");
        await Until(() => step.Issues.Summary == "");
        Assert.That(step.Issues.HasWarning, Is.False);
        Assert.That(vm.Review.HasIssues, Is.False);
        Assert.That(vm.SelectedTab, Is.Zero); // 消えたタブを選んだままにしない
    }

    [Test, Wpf]
    public async Task 更新の注意は本番のcmdに関わるときだけ出す()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe");
        vm.Editor.Job.Steps[0].Enabled = false;
        (vm.Editor.Job.Steps[1].Args, vm.Editor.Job.Steps[1].TestArgs) = ("/x", "/x"); // 本番と同じ
        _dialogs.File = Path.Combine(dir, "out.toml");
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Questions, Is.Empty);
        Assert.That(_files.Written, Has.Exactly(1).Items);

        vm.Editor.Job.Steps.Add(new StepViewModel { Name = Step.UnreadMark + "copy a b" });
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        var question = _dialogs.Questions.Single(); // 注意点と変わる行を1回で見せる
        Assert.That(question, Does.Contain("copy a b"));
        Assert.That(question, Does.Contain("無効のステップ 1件: a"));
        Assert.That(question, Does.Not.Contain("テスト引数"));
        Assert.That(_dialogs.Changes, Is.Not.Empty);
        Assert.That(_dialogs.Careful, Is.True);
    }

    [Test, Wpf]
    public async Task テストの確認に引数が空か本番と同じ行を出す()
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        vm.Editor.Job.Steps[1].Args = "/prod";
        (vm.Editor.Job.Steps[2].Args, vm.Editor.Job.Steps[2].TestArgs) = ("/x", "/x");
        await vm.Tests.TestAllCommand.ExecuteAsync(null);
        var question = _dialogs.Questions.Single();
        Assert.That(question, Does.Contain("a: テスト引数が空なので、引数なしで動きます(本番と同じ)\n"));
        Assert.That(question, Does.Contain("b: テスト引数が空なので、引数なしで動きます\n"));
        Assert.That(question, Does.Contain("c: テスト引数が本番と同じです"));
    }

    [Test, Wpf]
    public async Task 本番の引数でも確かめてから実行できる()
    {
        var runner = new FakeRunner();
        var vm = Create(runner, @"D:\a.exe", @"D:\b.exe");
        (vm.Editor.Job.Steps[0].Args, vm.Editor.Job.Steps[0].TestArgs) = ("/prod", "/test \"閉じ忘れ");
        vm.Editor.Job.Steps[0].Enabled = false;
        Select(vm, 0);
        _dialogs.Answer = false;
        await vm.Tests.RunSelectedCommand.ExecuteAsync(null);
        Assert.That(runner.Content, Is.Null);
        var question = _dialogs.Questions.Single();
        Assert.That(question, Does.Contain("本番の引数で"));
        Assert.That(question, Does.Contain(@"D:\a.exe /prod"));
        Assert.That(question, Does.Contain("a: 無効にしている行です"));
        Assert.That(question, Does.Not.Contain("テスト引数"));

        _dialogs.Answer = true;
        await vm.Tests.RunSelectedCommand.ExecuteAsync(null);
        Assert.That(runner.Content, Does.Contain("\"%CB_EXE%\" /prod\r\n"));
        Assert.That(runner.Content, Does.Not.Contain("/test"));

        await vm.Tests.RunAllCommand.ExecuteAsync(null);
        Assert.That(runner.Content, Does.Contain("b.exe"));
        Assert.That(runner.Content, Does.Not.Contain("a.exe"));
    }

    [Test, Wpf]
    public void 使えなくなった終了コードの指定があれば開いたときに知らせる()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var file = Path.Combine(dir, "job.toml");
        File.WriteAllText(file, "[[step]]\nname = 'a'\npath = 'D:\\a.exe'\nsuccess_codes = [0, 1]\n");
        Create().File.Open(file);
        Assert.That(_dialogs.Infos.Single(), Does.Contain("a: 0, 1"));
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++) await Task.Delay(25);
        Assert.That(condition(), Is.True);
    }

    [Test, Wpf]
    public void ネットワークドライブは確認してUNCにする()
    {
        Assert.That(Create(null, @"Z:\a.exe").Editor.SelectedStep!.Path, Is.EqualTo(@"\\sv\share\a.exe"));
        _dialogs.Answer = false;
        Assert.That(Create(null, @"Z:\a.exe").Editor.SelectedStep!.Path, Is.EqualTo(@"Z:\a.exe"));
    }

    [Test, Wpf]
    public void 貼り付けた複数行のパスを選択行の次に追加する()
    {
        var vm = Create(null, @"D:\a.exe", @"D:\z.exe");
        vm.Editor.SelectedStep = vm.Editor.Job.Steps[0];
        _clipboard.Text = "\"D:\\my app\\b.exe\"\r\n\r\n  D:\\c.BAT  \n";
        vm.Steps.PasteCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("abcz"));
        Assert.That(vm.Editor.Job.Steps[1].Path, Is.EqualTo(@"D:\my app\b.exe"));
        Assert.That(vm.Editor.SelectedStep!.Path, Is.EqualTo(@"D:\c.BAT"));
        Assert.That(_dialogs.Errors, Is.Empty);
    }

    [Test, Wpf]
    public void コピーしたファイルは文字より優先して貼り付ける()
    {
        var vm = Create();
        _clipboard.Files = [@"D:\a.exe"];
        _clipboard.Text = @"D:\b.exe";
        vm.Steps.PasteCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("a"));
    }

    [Wpf]
    [TestCase("")]
    [TestCase("ただの文章")]
    public void パスでないものの貼り付けは断る(string text)
    {
        var vm = Create();
        _clipboard.Text = text;
        vm.Steps.PasteCommand.Execute(null);
        Assert.That(vm.Editor.Job.Steps, Is.Empty);
        Assert.That(_dialogs.Errors, Has.Exactly(1).Items);
    }

    [Test]
    public void 実行ファイル欄に貼った引用符は外す()
        => Assert.That(new StepViewModel { Path = "\"D:\\my app\\a.exe\"" }.Path, Is.EqualTo(@"D:\my app\a.exe"));

    [Test, Wpf]
    public void 対象外のファイルのドロップは断る()
    {
        var vm = Create();
        vm.DropFiles([@"D:\a.bat", @"D:\b.txt"], 0);
        Assert.That(Names(vm), Is.EqualTo("a"));
        Assert.That(_dialogs.Errors, Has.Exactly(1).Items);
    }

    [Test, Wpf]
    public void 保存すると未保存の印が消え開き直せる()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        _dialogs.File = Path.Combine(dir, "job.toml");
        vm.File.SaveCommand.Execute(null);
        Assert.That(vm.File.Title, Is.EqualTo("job.toml - CmdBuilder"));
        vm.File.NewCommand.Execute(null);
        Assert.That(_dialogs.Questions, Is.Empty);
        Assert.That(vm.Editor.Job.Steps, Is.Empty);
        vm.File.OpenCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("a"));
    }

    /// <summary>行aを保存した状態から、エディターで名前をbに書き換える。</summary>
    private async Task<(MainViewModel Vm, string File)> EditOutside(string dir, Action<MainViewModel>? before = null)
    {
        var vm = Create(null, @"D:\a.exe");
        var file = _dialogs.File = Path.Combine(dir, "job.toml");
        await vm.File.SaveCommand.ExecuteAsync(null);
        before?.Invoke(vm);
        Rewrite(file, "name = 'a'", "name = 'b'");
        return (vm, file);
    }

    private static void Rewrite(string file, string from, string to)
    {
        var text = File.ReadAllText(file);
        Assert.That(text, Does.Contain(from));
        File.WriteAllText(file, text.Replace(from, to));
    }

    [Test, Wpf]
    public async Task ほかで変わった設定ファイルを読み込み直し元に戻せる()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var (vm, _) = await EditOutside(dir);
        _dialogs.IsOpen = true; // 確認画面を閉じるまで待つ
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.That(Names(vm), Is.EqualTo("a"));

        _dialogs.IsOpen = false;
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.That(Names(vm), Is.EqualTo("b"));
        Assert.That(vm.File.Title, Is.EqualTo("job.toml - CmdBuilder"));
        Assert.That(_dialogs.Questions, Is.Empty);
        Assert.That(vm.Notice.Message, Does.Contain("読み込みました"));

        vm.Editor.UndoCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("a"));
        Assert.That(vm.File.Title, Does.StartWith("●"));
    }

    [Wpf]
    [TestCase(true, "b")]
    [TestCase(false, "a")]
    public async Task 未保存の変更があればどちらを残すか尋ねる(bool reload, string name)
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var (vm, file) = await EditOutside(dir, vm => vm.Editor.SelectedStep!.Args = "/x");
        _dialogs.Answer = reload;
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        await vm.Outside.CheckCommand.ExecuteAsync(null); // 一度答えたら、もう尋ねない
        Assert.That(_dialogs.Questions, Has.Exactly(1).Items);
        Assert.That(Names(vm), Is.EqualTo(name));
        Assert.That(vm.File.Title.StartsWith('●'), Is.EqualTo(!reload));

        await vm.File.SaveCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Questions, Has.Exactly(1).Items);
        Assert.That(File.ReadAllText(file), Does.Contain($"name = '{name}'"));
    }

    [Test, Wpf]
    public async Task コメントだけの変更では尋ねず画面の変更も残す()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        _dialogs.File = Path.Combine(dir, "job.toml");
        await vm.File.SaveCommand.ExecuteAsync(null);
        vm.Editor.SelectedStep!.Args = "/x";
        File.AppendAllText(_dialogs.File, "\n# メモ\n");
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.That(vm.Editor.SelectedStep.Args, Is.EqualTo("/x"));
        Assert.That(vm.File.Title, Does.StartWith("●"));
        Assert.That(_dialogs.Questions, Is.Empty);
    }

    [Test, Wpf]
    public async Task 書き方に誤りがあれば画面を残して1回だけ知らせる()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var (vm, file) = await EditOutside(dir);
        var good = File.ReadAllText(file);
        File.WriteAllText(file, good + "\n[[step");
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Errors.Single(), Does.Contain("TOMLの書式"));
        Assert.That(Names(vm), Is.EqualTo("a"));

        File.WriteAllText(file, good);
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.That(Names(vm), Is.EqualTo("b"));
    }

    [Test, Wpf]
    public async Task ほかで変わった設定ファイルは確認なしに上書きしない()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var (vm, file) = await EditOutside(dir);
        _dialogs.Answer = false;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Questions[^1], Does.Contain("ほかで変更されています"));
        Assert.That(File.ReadAllText(file), Does.Contain("name = 'b'"));
        Assert.That(_files.Written, Is.Empty);

        _dialogs.Answer = true;
        await vm.File.SaveCommand.ExecuteAsync(null);
        Assert.That(File.ReadAllText(file), Does.Contain("name = 'a'"));
    }

    [Test, Wpf]
    public async Task 控えから戻したあともほかでの変更に気づく()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        await EditOutside(dir, vm => { vm.Editor.SelectedStep!.Args = "/x"; vm.Editor.Commit(); });
        _drafts.Abandoned.Add(new("1", _drafts.Current!, DateTime.Now));
        var next = Create();
        next.Drafts.OfferRestore();
        Assert.That(Names(next), Is.EqualTo("a"));
        await next.Outside.CheckCommand.ExecuteAsync(null);
        Assert.That(Names(next), Is.EqualTo("b"));
        Assert.That(_dialogs.Questions[^1], Does.Contain("どちらを使いますか"));
    }

    [Test, Wpf]
    public async Task 設定ファイルを選んだ状態でフォルダーを開く()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        OnlyFolder(dir);
        var vm = Create(null, @"D:\a.exe");
        await vm.JobFolder.OpenCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Errors.Single(), Does.Contain("先に保存"));

        // 場所を決めただけなら、フォルダーだけを開く
        var file = Path.Combine(dir, "job.toml");
        vm.File.SaveLocation.Input = file;
        await vm.File.ApplyLocationCommand.ExecuteAsync(null);
        await vm.JobFolder.OpenCommand.ExecuteAsync(null);
        Assert.That(_folders.Opened, Is.EqualTo([dir]));
        Assert.That(_folders.Selected, Is.Empty);

        await vm.File.SaveCommand.ExecuteAsync(null);
        vm.Editor.SelectedStep!.Args = "/x";
        vm.Editor.Commit();
        await vm.JobFolder.OpenCommand.ExecuteAsync(null);
        Assert.That(_folders.Selected, Is.EqualTo([file]));
        Assert.That(vm.File.IsDirty, Is.True); // 開くだけなので、保存も確認もしない
        Assert.That(_dialogs.Questions, Is.Empty);
    }
    [Test, Wpf]
    public void 保存の確認を取り消すと閉じない()
    {
        var vm = Create(null, @"D:\a.exe");
        Assert.That(vm.ConfirmClose(), Is.False);
        _dialogs.SaveAnswer = false;
        Assert.That(vm.ConfirmClose(), Is.True);
    }

    [Test, Wpf]
    public async Task エラーがなければcmdを更新する()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, "a.exe");
        _dialogs.File = Path.Combine(dir, "out.toml");
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_files.Written, Is.Empty);
        Assert.That(File.Exists(_dialogs.File), Is.False);
        Assert.That(_dialogs.Errors.Single(), Does.Contain("絶対パス"));

        vm.Editor.SelectedStep!.Path = @"D:\a.exe";
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_files.Written[Path.Combine(dir, "out.cmd")], Does.Contain("\"CB_EXE=D:\\a.exe\""));
        Assert.That(vm.Notice.Message, Does.Contain("out.cmd"));
        Assert.That(_dialogs.Infos, Is.Empty);
    }

    [Test, Wpf]
    public async Task 設定ファイルを落として開きexeを足して同じ場所のcmdを更新する()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var toml = Path.Combine(dir, "サンプル.toml");
        var cmd = Path.Combine(dir, "サンプル.cmd");
        _dialogs.File = toml;
        await Create(null, @"D:\a.exe").Output.UpdateCmdCommand.ExecuteAsync(null); // 未保存なら保存先を尋ねる
        Assert.That(_files.Written[cmd], Does.Contain("a.exe"));

        _dialogs.File = null; // 2回目からは尋ねない
        var vm = Create();
        vm.DropFiles([toml], 0);
        Assert.That(Names(vm), Is.EqualTo("a"));
        vm.DropFiles([@"D:\b.exe"], 1);
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);

        Assert.That(_files.Written[cmd], Does.Contain("b.exe"));
        Assert.That(File.ReadAllText(toml), Does.Contain("b.exe"));
        Assert.That(vm.File.Title, Is.EqualTo("サンプル.toml - CmdBuilder"));
        Assert.That(_dialogs.Errors, Is.Empty);
    }

    [Test, Wpf]
    public async Task 生成したcmdを落とすか開くと対の設定ファイルを開く()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var cmd = Path.Combine(dir, "job.cmd");
        _dialogs.File = Path.Combine(dir, "job.toml");
        await Create(null, @"D:\a.exe").Output.UpdateCmdCommand.ExecuteAsync(null);

        var vm = Create();
        vm.DropFiles([cmd], 0);
        Assert.That(Names(vm), Is.EqualTo("a"));
        Assert.That(vm.File.Title, Is.EqualTo("job.toml - CmdBuilder"));
        Assert.That(vm.Notice.Message, Does.Contain("job.cmd の元の設定ファイル"));

        vm = Create();
        _dialogs.File = cmd;
        vm.File.OpenCommand.Execute(null);
        Assert.That(vm.File.Title, Is.EqualTo("job.toml - CmdBuilder"));
        Assert.That(_dialogs.Questions, Is.Empty);
        Assert.That(_dialogs.Errors, Is.Empty);
    }

    [Test, Wpf]
    public void 手書きのcmdの隣に設定ファイルがあればどちらを開くか選べる()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var (toml, cmd) = (Path.Combine(dir, "job.toml"), Path.Combine(dir, "job.cmd"));
        Assert.That(Create(null, @"D:\a.exe").File.SaveTo(toml), Is.True);
        _files.Written[cmd] = @"D:\b.exe";
        var vm = Create();
        _dialogs.CmdAnswer = CmdUse.OpenJob;
        vm.DropFiles([cmd], 0);
        Assert.That(_dialogs.OfferedJob, Is.EqualTo(toml));
        Assert.That(Names(vm), Is.EqualTo("a"));

        _dialogs.CmdAnswer = CmdUse.Read;
        vm.DropFiles([cmd], 0);
        Assert.That(Names(vm), Is.EqualTo("b"));

        _files.Exists = _ => false;
        _dialogs.CmdAnswer = null;
        vm.DropFiles([cmd], 0);
        Assert.That(_dialogs.OfferedJob, Is.Null);
    }

    [Test, Wpf]
    public void 手書きのcmdを落として中身を読み取る()
    {
        _files.Written[@"D:\サンプル.cmd"] = "D:\\a.exe /x\r\ncopy a b\r\nD:\\b.exe";
        var vm = Create();
        _dialogs.CmdAnswer = CmdUse.Read;
        vm.DropFiles([@"D:\サンプル.cmd"], 0);
        Assert.That(vm.Editor.Job.Steps, Has.Count.EqualTo(3));
        Assert.That(vm.File.Title, Is.EqualTo("● 無題 - CmdBuilder")); // 未保存として扱う
        Assert.That(vm.Import.Summary, Does.Contain("copy a b"));
        Assert.That(_dialogs.Infos, Is.Empty);
        Assert.That(vm.SelectedTab, Is.EqualTo(3));
        vm.Editor.UndoCommand.Execute(null);
        Assert.That(vm.Editor.Job.Steps, Has.Count.EqualTo(3));
    }

    [Wpf]
    [TestCase(CmdUse.AddLine, 1)]
    [TestCase(null, 0)]
    public void 落としたcmdは呼び出す1行にもできる(CmdUse? answer, int count)
    {
        var vm = Create();
        _dialogs.CmdAnswer = answer;
        vm.DropFiles([@"D:\サンプル.cmd"], 0);
        Assert.That(vm.Editor.Job.Steps, Has.Count.EqualTo(count));
    }

    [Wpf]
    [TestCase("copy a b")]
    [TestCase(null)]
    public void 読み取れないcmdでは今のジョブを残す(string? content)
    {
        var vm = Create(null, @"D:\a.exe");
        _files.Exists = _ => false; // 対になる設定ファイルが無い
        _files.Written[@"D:\x.cmd"] = content ?? CmdGenerator.Generate(vm.Editor.Job.ToModel());
        _dialogs.CmdAnswer = CmdUse.Read;
        _dialogs.SaveAnswer = false;
        vm.DropFiles([@"D:\x.cmd"], 0);
        Assert.That(Names(vm), Is.EqualTo("a"));
        Assert.That(_dialogs.Errors, Has.Exactly(1).Items);
    }

    [Test, Wpf]
    public async Task 自作のcmdは確認なしに上書きしない()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        vm.Editor.SelectedStep!.TestArgs = "/t"; // ほかの注意点をなくす
        _dialogs.File = Path.Combine(dir, "job.toml");
        var cmd = Path.Combine(dir, "job.cmd");
        _files.Written[cmd] = "echo 手書き";
        _dialogs.Answer = false;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Questions.Single(), Does.Contain("上書き"));
        Assert.That(_files.Written[cmd], Is.EqualTo("echo 手書き"));
        Assert.That(File.Exists(_dialogs.File), Is.False);
    }

    [Test, Wpf]
    public async Task エラーがあれば設定ファイルもcmdも更新しない()
    {
        var vm = Create(null, "a.exe");
        _dialogs.File = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".toml");
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Errors, Has.Exactly(1).Items);
        Assert.That(_files.Written, Is.Empty);
        Assert.That(File.Exists(_dialogs.File), Is.False);
    }

    [Test, Wpf]
    public async Task テスト実行の結果が行とログに出る()
    {
        var runner = new FakeRunner("##CMDBUILDER## START 0", "hello##CMDBUILDER## OK 0 0", "##CMDBUILDER## START 1");
        var vm = Create(runner, @"D:\a.exe", @"D:\b.exe");
        List<string> log = [];
        vm.Tests.LogAppended += log.Add;


        foreach (var s in vm.Editor.Job.Steps) s.TestArgs = "/test";
        var run = vm.Tests.TestAllCommand.ExecuteAsync(null);
        Assert.That(vm.Steps.DeleteCommand.CanExecute(null), Is.False);
        Assert.That(vm.Tests.CancelRunCommand.CanExecute(null), Is.True);
        await run;

        Assert.That(runner.Content, Does.Contain("\"%CB_EXE%\" /test"));
        Assert.That(vm.Editor.Job.Steps[0].Status, Does.StartWith("✓ 成功 (0) "));
        Assert.That(vm.Editor.Job.Steps[1].Status, Is.EqualTo("中断"));
        Assert.That(vm.Tests.Progress.Text, Does.StartWith("実行終了: 成功 1・未完了 1"));
        Assert.That((vm.Tests.Progress.Done, vm.Tests.Progress.Total), Is.EqualTo((1, 2)));
        Assert.That(log, Is.EqualTo(["---- テスト引数で実行 ----", "hello", "---- 実行が終わりました (終了コード 0) ----"]));
        Assert.That(vm.Steps.DeleteCommand.CanExecute(null), Is.True);

        vm.Editor.UndoCommand.Execute(null); // 行が作り直され、結果も消える
        Assert.That(vm.Tests.Progress.Text, Is.EqualTo(""));
    }

    private static void Select(MainViewModel vm, params int[] rows)
        => vm.Editor.Select([.. rows.Select(i => vm.Editor.Job.Steps[i])]);

    [Test, Wpf]
    public void 選んだ複数の行をまとめて動かす()
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe", @"D:\d.exe");
        // 画面のボタンと同じく、知らせを受けたその場で押せるかを調べる
        foreach (var c in new[] { vm.Steps.MoveUpCommand, vm.Steps.MoveDownCommand, vm.Steps.DeleteCommand, vm.Steps.DuplicateCommand })
            c.CanExecuteChanged += (_, _) => c.CanExecute(null);
        Select(vm, 1, 3);
        Assert.That(vm.Steps.MoveDownCommand.CanExecute(null), Is.False); // 末尾の行を含む
        Assert.That(vm.Editor.SelectionNote, Does.Contain("2行を選んでいます"));
        vm.Steps.MoveUpCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("badc"));
        Assert.That(vm.Steps.MoveUpCommand.CanExecute(null), Is.False);
        vm.Steps.MoveDownCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("abcd"));

        vm.Steps.Drop([vm.Editor.Job.Steps[3], vm.Editor.Job.Steps[0]], 2);
        Assert.That(Names(vm), Is.EqualTo("badc"));
        Assert.That(string.Concat(vm.Editor.SelectedSteps.Select(x => x.Name)), Is.EqualTo("ad"));

        vm.Steps.DuplicateCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("badadc"));
        vm.Steps.DeleteCommand.Execute(null);
        Assert.That(Names(vm), Is.EqualTo("badc"));
        Assert.That(vm.Editor.SelectedSteps.Single().Name, Is.EqualTo("c"));
    }

    [Test, Wpf]
    public void 複製した行を直しても元の行は変わらない()
    {
        var vm = Create(null, @"D:\a.exe");
        var original = vm.Editor.SelectedStep!;
        (original.Args, original.Enabled) = ("/x", false);
        vm.Steps.DuplicateCommand.Execute(null);
        Assert.That((vm.Editor.SelectedStep!.Args, vm.Editor.SelectedStep.Enabled), Is.EqualTo(("/x", false)));
        vm.Editor.SelectedStep.Args = "/y";
        Assert.That(original.Args, Is.EqualTo("/x"));
    }

    [Test, Wpf]
    public void 対象がない操作は押せない()
    {
        var vm = Create();
        System.Windows.Input.ICommand[] commands = [vm.Editor.UndoCommand, vm.Editor.RedoCommand, vm.Steps.DuplicateCommand,
            vm.Steps.MoveUpCommand, vm.Steps.MoveDownCommand, vm.Steps.DeleteCommand,
            vm.Tests.TestAllCommand, vm.Tests.TestSelectedCommand];
        Assert.That(commands.Any(c => c.CanExecute(null)), Is.False);

        AddComment(vm);
        Assert.That(vm.Editor.UndoCommand.CanExecute(null), Is.True);
        Assert.That(vm.Steps.DeleteCommand.CanExecute(null), Is.True);
        Assert.That(vm.Tests.TestAllCommand.CanExecute(null), Is.False); // コメントだけ

        vm.Editor.UndoCommand.Execute(null);
        Assert.That(vm.Editor.UndoCommand.CanExecute(null), Is.False);
        Assert.That(vm.Editor.RedoCommand.CanExecute(null), Is.True);
    }

    [Test, Wpf]
    public async Task 選んだ行だけをテストする()
    {
        var runner = new FakeRunner();
        var vm = Create(runner, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        foreach (var s in vm.Editor.Job.Steps) s.TestArgs = "/t";
        Select(vm); // 選択を外す
        Assert.That(vm.Tests.TestSelectedCommand.CanExecute(null), Is.False);
        Assert.That(vm.Tests.TestAllCommand.CanExecute(null), Is.True);
        Select(vm, 0, 2);
        await vm.Tests.TestSelectedCommand.ExecuteAsync(null);
        Assert.That(runner.Content, Does.Contain("a.exe"));
        Assert.That(runner.Content, Does.Not.Contain("b.exe"));
        Assert.That(runner.Content, Does.Contain("c.exe"));
    }

    [Test, Wpf]
    public void 取り込んだ後の保存先は元のcmdのフォルダーから始まる()
    {
        _files.Written[@"D:\作業\サンプル.cmd"] = "D:\\a.exe";
        var vm = Create();
        _dialogs.CmdAnswer = CmdUse.Read;
        vm.DropFiles([@"D:\作業\サンプル.cmd"], 0);
        vm.File.SaveCommand.Execute(null); // 保存先は選ばずに閉じる
        Assert.That((_dialogs.FileName, _dialogs.Directory), Is.EqualTo(("サンプル", @"D:\作業")));

        _dialogs.SaveAnswer = false;
        vm.File.NewCommand.Execute(null);
        Assert.That(vm.Import.HasSummary, Is.False);
        Assert.That(vm.SelectedTab, Is.Zero);
        vm.File.SaveCommand.Execute(null);
        Assert.That(_dialogs.Directory, Is.EqualTo(""));
    }

    [Test, Wpf]
    public async Task 共有フォルダーのexeは保存するとcmdからの相対パスになる()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var share = @"\\localhost\" + dir.Replace(':', '$'); // 実際に書ける共有の代わりに、比べるときだけ使う
        _files.Unc = path => path.StartsWith(dir) ? share + path[dir.Length..] : null;
        Directory.CreateDirectory(Path.Combine(dir, "jobs"));
        var vm = Create(null, share + @"\bin\a.exe", @"D:\other\b.exe");
        vm.Editor.Job.Steps[0].WorkDir = share + @"\data";
        _dialogs.File = Path.Combine(dir, "jobs", "job.toml");
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(vm.Editor.Job.Steps.Select(s => s.Path), Is.EqualTo([@"..\bin\a.exe", @"D:\other\b.exe"]));
        Assert.That(vm.Editor.Job.Steps[0].WorkDir, Is.EqualTo(@"..\data"));
        Assert.That(_files.Written[Path.Combine(dir, "jobs", "job.cmd")], Does.Contain(@"CB_EXE=%~dp0..\bin\a.exe"));
        Assert.That(vm.Review.Preview, Is.EqualTo(_files.Written[Path.Combine(dir, "jobs", "job.cmd")]));
        Assert.That(vm.File.Title, Does.Not.StartWith("●"));

        // 保存したあとに足したものは、はじめから相対パスになる
        vm.Steps.AddRowCommand.Execute(null);
        _dialogs.File = Path.Combine(dir, "jobs", "c.exe");
        vm.Steps.BrowseExeCommand.Execute(null);
        Assert.That((vm.Editor.SelectedStep!.Name, vm.Editor.SelectedStep.Path), Is.EqualTo(("c", "c.exe")));

        // 別の場所に保存しても、同じexeを指す
        Directory.CreateDirectory(Path.Combine(dir, "x", "y"));
        _dialogs.File = Path.Combine(dir, "x", "y", "job.toml");
        vm.File.SaveAsCommand.Execute(null);
        Assert.That(vm.Editor.Job.Steps.Select(s => s.Path), Is.EqualTo([@"..\..\bin\a.exe", @"D:\other\b.exe", @"..\..\jobs\c.exe"]));
        Assert.That(vm.Editor.UndoCommand.CanExecute(null), Is.False); // 前の場所が基準の相対パスには戻さない
    }

    [Test, Wpf]
    public void 直せる絶対パスがあるときだけ相対パスにするボタンを出す()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        Assert.That(vm.Paths.HasAbsolutePaths, Is.False);
        _dialogs.File = Path.Combine(dir, "job.toml");
        vm.File.SaveCommand.Execute(null);
        Assert.That(vm.Paths.HasAbsolutePaths, Is.False); // 別の場所なので直せない

        vm.Editor.SelectedStep!.Path = Path.Combine(dir, "bin", "a.exe");
        vm.Editor.Commit();
        Assert.That(vm.Paths.HasAbsolutePaths, Is.True);
        Assert.That(vm.Paths.UseRelativeForAllLabel, Is.EqualTo("1件を相対パスにする"));
        vm.Paths.UseRelativeForAllCommand.Execute(null);
        Assert.That(vm.Paths.HasAbsolutePaths, Is.False);
        Assert.That(vm.Editor.SelectedStep!.Path, Is.EqualTo(@"bin\a.exe"));
        Assert.That(vm.Notice.Message, Does.Contain("1件"));
        vm.Editor.UndoCommand.Execute(null);
        Assert.That(vm.Editor.SelectedStep!.Path, Is.EqualTo(Path.Combine(dir, "bin", "a.exe")));
        Assert.That(vm.Paths.HasAbsolutePaths, Is.True);
    }

    [Test, Wpf]
    public void 行ごとに相対パスと絶対パスを切り替え保存しても戻さない()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var (exe, data) = (Path.Combine(dir, "bin", "a.exe"), Path.Combine(dir, "data"));
        var vm = Create(null, exe, @"D:\other\b.exe");
        vm.Editor.SelectAt(0);
        vm.Editor.SelectedStep!.WorkDir = data;
        Assert.That(vm.Paths.ToggleCommand.CanExecute(null), Is.False); // 基準になる場所がまだない
        Assert.That(vm.Paths.ToggleHint, Does.Contain("場所を決める"));

        var file = Path.Combine(dir, "job.toml");
        Assert.That(vm.File.SaveTo(file), Is.True);
        var step = vm.Editor.SelectedStep;
        Assert.That((step.Path, step.WorkDir, vm.Paths.ToggleLabel), Is.EqualTo((@"bin\a.exe", "data", "絶対パスにする")));
        vm.Paths.ToggleCommand.Execute(null);
        Assert.That((step.Path, step.WorkDir, vm.Paths.ToggleLabel), Is.EqualTo((exe, data, "相対パスにする")));
        Assert.That(vm.File.SaveTo(file), Is.True);
        Assert.That(step.Path, Is.EqualTo(exe));
        vm.Paths.ToggleCommand.Execute(null);
        Assert.That((step.Path, step.WorkDir), Is.EqualTo((@"bin\a.exe", "data")));

        vm.Editor.SelectAt(1);
        Assert.That(vm.Paths.ToggleCommand.CanExecute(null), Is.False); // 別の場所なので直せない
        Assert.That(vm.Paths.ToggleHint, Does.Contain("相対パスにできません"));
        vm.Steps.AddRowCommand.Execute(null);
        Assert.That(vm.Paths.ToggleCommand.CanExecute(null), Is.False);
        Assert.That(vm.Paths.ToggleHint, Does.Contain("実行ファイルを指定する"));
    }

    [Test, Wpf]
    public void 選んだ行だけをまとめて相対パスか絶対パスにする()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        string Full(string name) => Path.Combine(dir, name);
        var vm = Create(null, Full("a.exe"), Full("b.exe"), Full("c.exe"));
        Assert.That(vm.File.SaveTo(Full("job.toml")), Is.True);
        string[] Paths() => [.. vm.Editor.Job.Steps.Select(s => s.Path)];

        Select(vm, 0, 2);
        Assert.That(vm.Paths.UseRelativeCommand.CanExecute(null), Is.False);
        vm.Paths.UseAbsoluteCommand.Execute(null);
        Assert.That(Paths(), Is.EqualTo([Full("a.exe"), "b.exe", Full("c.exe")]));
        Assert.That(vm.Paths.UseAbsoluteCommand.CanExecute(null), Is.False);
        vm.Editor.UndoCommand.Execute(null); // まとめて1回で戻る
        Assert.That(Paths(), Is.EqualTo(["a.exe", "b.exe", "c.exe"]));
        vm.Editor.RedoCommand.Execute(null);

        Select(vm, 0, 1);
        vm.Paths.UseRelativeCommand.Execute(null);
        Assert.That(Paths(), Is.EqualTo(["a.exe", "b.exe", Full("c.exe")]));
        vm.Editor.CanEdit = false; // 実行中
        Assert.That(vm.Paths.UseAbsoluteCommand.CanExecute(null) || vm.Paths.ToggleCommand.CanExecute(null), Is.False);
    }

    [Test]
    public void 絶対パスにするときはネットワークドライブを共有の名前で書く()
    {
        var paths = new PathConverter(new FakeFiles());
        Assert.That(paths.ExpandToShare(@"..\bin\a.exe", @"Z:\jobs"), Is.EqualTo(@"\\sv\share\bin\a.exe"));
        Assert.That(paths.ExpandToShare(@"%BIN%\a.exe", @"Z:\jobs"), Is.EqualTo(@"%BIN%\a.exe"));
        Assert.That(paths.ExpandToShare(@"bin\a.exe", null), Is.EqualTo(@"bin\a.exe"));
    }

    [Test, Wpf]
    public async Task テストでは相対パスを設定ファイルの場所から探す()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var runner = new FakeRunner();
        var vm = Create(runner, Path.Combine(dir, "bin", "a.exe"));
        vm.Editor.SelectedStep!.TestArgs = "/t";
        _dialogs.File = Path.Combine(dir, "job.toml");
        vm.File.SaveCommand.Execute(null);
        Assert.That(vm.Editor.SelectedStep!.Path, Is.EqualTo(@"bin\a.exe"));
        await vm.Tests.TestAllCommand.ExecuteAsync(null);
        Assert.That(runner.Content, Does.Contain($"CB_EXE={Path.Combine(dir, "bin", "a.exe")}"));
        Assert.That(_dialogs.Questions[^1], Does.Contain(Path.Combine(dir, "bin", "a.exe")));
    }

    // 新しく作る場所として dir だけがある状態
    private void OnlyFolder(string dir) => (_files.Exists, _files.Folders) = (File.Exists, f => f.TrimEnd('\\') == dir);

    [Test, Wpf]
    public async Task 場所を先に入力すると保存先になり保存するまでファイルは作らない()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        Directory.CreateDirectory(Path.Combine(dir, "bin"));
        File.WriteAllText(Path.Combine(dir, "bin", "a.exe"), "");
        OnlyFolder(dir);
        var vm = Create(null, Path.Combine(dir, "bin", "a.exe"));
        var place = vm.File.SaveLocation;
        Assert.That((place.Input, place.IsSettled), Is.EqualTo(("", false)));
        Assert.That(vm.File.Title, Is.EqualTo("無題 - CmdBuilder"));

        place.Input = $"\"{Path.Combine(dir, "サンプル")}\""; // 拡張子は省ける
        Assert.That(place.Hint, Does.Contain("サンプル.toml と サンプル.cmd"));
        Assert.That(await vm.File.ApplyLocation(), Is.True);
        Assert.That((place.Input, place.IsSettled), Is.EqualTo((Path.Combine(dir, "サンプル.toml"), true))); // 欄は残り、決まった場所を示す
        Assert.That(vm.File.IsPlanned, Is.True);
        Assert.That(vm.Editor.SelectedStep!.Path, Is.EqualTo(@"bin\a.exe")); // 場所が決まれば相対パスになる
        Assert.That(File.Exists(Path.Combine(dir, "サンプル.toml")), Is.False);

        place.Input = Path.Combine(dir, "別サンプル.cmd"); // 名前を間違えたので直す
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null); // Enterを押さずに更新しても、入力した場所にできる
        Assert.That(File.Exists(Path.Combine(dir, "別サンプル.toml")), Is.True);
        Assert.That(_files.Written.Keys, Does.Contain(Path.Combine(dir, "別サンプル.cmd")));
        Assert.That(File.Exists(Path.Combine(dir, "サンプル.toml")), Is.False);
        Assert.That(vm.File.IsPlanned, Is.False);
        Assert.That(_dialogs.FileName, Is.Null); // 保存先は尋ねない
    }

    [Test, Wpf]
    public async Task 今あるファイルの場所を入力すると確かめてから開く()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var toml = Path.Combine(dir, "job.toml");
        Assert.That(Create(null, @"D:\old.exe").File.SaveTo(toml), Is.True);
        OnlyFolder(dir);
        var vm = Create(null, @"D:\new.exe");
        vm.File.SaveLocation.Input = Path.Combine(dir, "job");
        _dialogs.SaveAnswer = null; // 取り消す
        vm.File.SaveCommand.Execute(null);
        await Until(() => vm.File.SaveLocation.Input == "");
        Assert.That(Names(vm), Is.EqualTo("new"));

        vm.File.SaveLocation.Input = Path.Combine(dir, "job");
        _dialogs.SaveAnswer = false;
        Assert.That(await vm.File.ApplyLocation(), Is.False);
        Assert.That(Names(vm), Is.EqualTo("old"));
        Assert.That(vm.File.Title, Does.Contain("job.toml"));
        Assert.That(vm.File.SaveLocation.Input, Is.EqualTo(toml));

        vm.File.NewCommand.Execute(null);
        Assert.That(vm.File.SaveLocation.Input, Is.EqualTo(""));
    }

    [Wpf]
    [TestCase("サンプル.toml", "で始まる場所")]
    [TestCase(@"D:\jobs\", "ファイル名を入力")]
    [TestCase(@"D:\jobs", "ファイル名を入力")]
    [TestCase(@"D:\none\サンプル.toml", @"フォルダーがありません: D:\none")]
    [TestCase(@"D:\jobs\サン?プル.toml", "使えない文字")]
    public async Task 使えない場所は欄の下で知らせて保存しない(string input, string expected)
    {
        OnlyFolder(@"D:\jobs");
        var vm = Create(null);
        vm.File.SaveLocation.Input = input;
        Assert.That(await vm.File.ApplyLocation(), Is.False);
        Assert.That(vm.File.SaveLocation.Hint, Does.Contain(expected));
        Assert.That(vm.File.SaveLocation.HasError, Is.True);
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_files.Written, Is.Empty);
        vm.File.SaveLocation.Input += "x";
        Assert.That(vm.File.SaveLocation.HasError, Is.False); // 直し始めたら消す
        vm.File.CancelLocationCommand.Execute(null);
        Assert.That(vm.File.SaveLocation.Input, Is.EqualTo(""));
    }

    [Test, Wpf]
    public async Task フォルダーを落とすと名前の入力を待つ()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        OnlyFolder(dir);
        var vm = Create(null);
        var focused = 0;
        vm.File.SaveLocation.FocusRequested += (_, _) => focused++;
        vm.DropFiles([dir], 0);
        Assert.That((vm.File.SaveLocation.Input, focused), Is.EqualTo((dir + "\\", 1)));
        Assert.That(_dialogs.Errors, Is.Empty);

        vm.File.SaveLocation.Input += "job";
        await vm.File.ApplyLocation();
        File.WriteAllText(Path.Combine(dir, "job.toml"), "別の人が作った");
        _dialogs.Answer = false;
        vm.File.SaveCommand.Execute(null); // 決めたあとにできたファイルは、黙って上書きしない
        Assert.That(_dialogs.Questions.Single(), Does.Contain("上書きしますか"));
        Assert.That(File.ReadAllText(Path.Combine(dir, "job.toml")), Is.EqualTo("別の人が作った"));

        _dialogs.Answer = true;
        vm.File.SaveCommand.Execute(null);
        Assert.That(vm.File.IsPlanned, Is.False);
        vm.DropFiles([dir], 0); // 保存したあとは、次のジョブの名前を待つ
        Assert.That((vm.File.SaveLocation.Input, focused), Is.EqualTo((dir + "\\", 2)));
    }

    [Wpf]
    [TestCase(true)]
    [TestCase(false)]
    [TestCase(null)]
    public async Task 保存済みのジョブで新しい場所を入力するとコピーか空かを尋ねる(bool? copy)
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        OnlyFolder(dir);
        var (first, second) = (Path.Combine(dir, "サンプル.toml"), Path.Combine(dir, "別サンプル.toml"));
        var vm = Create(null, @"D:\a.exe");
        Assert.That(vm.File.SaveTo(first), Is.True);
        var saved = File.ReadAllText(first);

        var place = vm.File.SaveLocation;
        place.Input = first.ToUpperInvariant(); // 同じ場所なら、何も尋ねない
        Assert.That(await vm.File.ApplyLocation(), Is.True);
        place.Input = ""; // 消しただけなら元に戻す
        Assert.That(await vm.File.ApplyLocation(), Is.True);
        Assert.That(place.Input, Is.EqualTo(first));
        Assert.That(_dialogs.Questions, Is.Empty);

        _dialogs.CopyAnswer = copy;
        place.Input = second;
        Assert.That(await vm.File.ApplyLocation(), Is.EqualTo(copy == true));
        Assert.That(_dialogs.Questions.Single(), Is.EqualTo("copy"));
        Assert.That(place.Input, Is.EqualTo(copy == null ? first : second));
        Assert.That(Names(vm), Is.EqualTo(copy == false ? "" : "a"));
        Assert.That(vm.File.IsPlanned, Is.EqualTo(copy != null));
        Assert.That(vm.File.Title.StartsWith('●'), Is.EqualTo(copy == true)); // コピーは、まだ保存していない
        Assert.That(File.Exists(second), Is.False);
        Assert.That(File.ReadAllText(first), Is.EqualTo(saved)); // 元のファイルは変えない
    }

    [Test, Wpf]
    public void 行を足してから実行ファイルを指定すると名前も入る()
    {
        var vm = Create(null, @"D:\a.exe", @"D:\c.exe");
        vm.Editor.Select([vm.Editor.Job.Steps[0]]);
        var requested = 0;
        vm.Steps.PathRequested += (_, _) => requested++;
        vm.Steps.AddRowCommand.Execute(null);
        var step = vm.Editor.SelectedStep!;
        Assert.That((requested, vm.Editor.Job.Steps.IndexOf(step)), Is.EqualTo((1, 1))); // 選んでいた行の次に入る
        Assert.That((step.Path, step.ListName), Is.EqualTo(("", "(名前なし)")));

        step.Path = "\"D:\\処理A.exe\"";
        Assert.That((step.Name, step.Path), Is.EqualTo(("", @"D:\処理A.exe"))); // 入力の途中では入れない
        step.FillName();
        Assert.That(step.Name, Is.EqualTo("処理A"));
        step.Path = ""; // 名前が同じでも、一緒には消さない
        step.FillName();
        Assert.That(step.Name, Is.EqualTo("処理A"));
        step.Name = "";
        _files.Unc = path => path.StartsWith("Z:") ? @"\\sv\share" + path[2..] : null;
        vm.Steps.SetExe(@"Z:\処理B.exe"); // 参照やドロップでも、ネットワークドライブなら変換する
        Assert.That((step.Name, step.Path), Is.EqualTo(("処理B", @"\\sv\share\処理B.exe")));

        vm.Steps.SetExe(@"D:\b.exe"); // すでにある名前は変えない
        Assert.That((step.Name, step.Path), Is.EqualTo(("処理B", @"D:\b.exe")));
    }

    [Test, Wpf]
    public void 一覧の番号はcmdと同じで並べ替えや種類の変更にもついてくる()
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        string Numbers() => string.Concat(vm.Editor.Job.Steps.Select(s => s.Name + s.Number));
        Assert.That(Numbers(), Is.EqualTo("a[1]b[2]c[3]"));

        vm.Editor.Job.Steps[1].Enabled = false; // 無効の行も数える
        vm.Steps.MoveUpCommand.Execute(null);
        Assert.That(Numbers(), Is.EqualTo("a[1]c[2]b[3]"));
        vm.Editor.Job.Steps[0].Path = ""; // コメント行は数えない
        Assert.That(Numbers(), Is.EqualTo("ac[1]b[2]"));
        vm.Editor.Commit();
        Assert.That(vm.Review.Preview, Does.Contain("rem [1] c\r\n"));
        Assert.That(vm.Review.Preview, Does.Contain("rem [2] b (無効"));

        vm.Editor.SelectAt(0);
        vm.Steps.DeleteCommand.Execute(null);
        Assert.That(Numbers(), Is.EqualTo("c[1]b[2]"));
    }

    [Test, Wpf]
    public void 番号や結果が変わっただけでは未保存にしない()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        vm.Editor.Commit();
        Assert.That(vm.File.IsDirty, Is.True);
        Assert.That(vm.File.SaveTo(Path.Combine(dir, "job.toml")), Is.True);
        Assert.That(vm.File.IsDirty, Is.False);

        vm.Editor.SelectedStep!.Status = "実行中";
        vm.Editor.Commit();
        Assert.That(vm.File.IsDirty, Is.False);
        vm.Editor.SelectedStep.Args = "/x";
        vm.Editor.Commit();
        Assert.That(vm.File.IsDirty, Is.True);
    }

    [Wpf]
    [TestCase(true)]
    [TestCase(false)]
    public async Task 足したばかりの行は入力するか離れるまでエラーを見せない(bool leave)
    {
        var vm = Create(null, Environment.ProcessPath!);
        vm.Steps.AddRowCommand.Execute(null);
        var step = vm.Editor.SelectedStep!;
        vm.Editor.Commit();
        await Task.Delay(400);
        Assert.That(step.Issues.HasError, Is.False);
        Assert.That(vm.Review.HasIssues, Is.False);

        if (leave) vm.Editor.SelectAt(0);
        else (step.Args, step.Args) = ("/x", "");
        await Until(() => step.Issues.HasError);
        Assert.That(vm.Review.HasIssues, Is.True);
    }

    [Test, Wpf]
    public async Task 足したばかりの行があればcmdは更新しない()
    {
        var vm = Create();
        vm.Steps.AddRowCommand.Execute(null);
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Errors.Single(), Does.Contain("名前か実行ファイルを入力してください"));
        Assert.That(_files.Written, Is.Empty);
    }

    [Test, Wpf]
    public void 進み具合に一覧と同じ番号を出す()
    {
        var progress = new TestProgressViewModel();
        progress.Start(1);
        Assert.That(progress.Text, Does.StartWith("(1/1件・"));
        progress.Apply(new StepViewModel { Name = "b", Number = "[2]" }, new TestStarted(1));
        Assert.That(progress.Text, Does.StartWith("[2] b (1/1件・"));
        progress.Finish([]);
    }

    [Test, Wpf]
    public void 実行ファイルを空にすると名前だけの行はコメントになり指定すれば戻る()
    {
        var vm = Create(null, @"D:\a.exe");
        var step = vm.Editor.SelectedStep!;
        List<string?> changed = [];
        step.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        step.Name = "前半の処理";
        step.Enabled = false;
        step.Path = "";
        Assert.That((step.IsComment, step.IsOff), Is.EqualTo((true, false))); // コメントに無効はない
        Assert.That(changed, Does.Contain(nameof(step.IsComment)));
        Assert.That(vm.Steps.ToggleEnabledCommand.CanExecute(null), Is.False);

        vm.Steps.SetExe(@"D:\b.exe");
        Assert.That((step.IsExe, step.Name), Is.EqualTo((true, "前半の処理")));
    }

    [Test]
    public void 名前のない行を開いても書き換えない()
        => Assert.That(StepViewModel.From(new Step { Path = @"D:\a.exe" }).Name, Is.EqualTo(""));

    [Test, Wpf]
    public async Task 既定では失敗しても次へ進み中断は行ごとに選ぶ()
    {
        var vm = Create(null, @"D:\a.exe");
        Assert.That(vm.Editor.SelectedStep!.StopOnError, Is.False);
        await Until(() => vm.Review.Preview.Contains("|| call :失敗しても続行"));
        vm.Editor.SelectedStep.StopOnError = true;
        await Until(() => vm.Review.Preview.Contains("|| goto :中断"));
        vm.Editor.UndoCommand.Execute(null);
        Assert.That(vm.Editor.SelectedStep!.StopOnError, Is.False);
    }

    [Test, Wpf]
    public void 控えから戻したジョブの場所を入力欄に示す()
    {
        _drafts.Abandoned.Add(new("1", new("version = 1", @"D:\job.toml"), DateTime.Now));
        var vm = Create(null);
        vm.Drafts.OfferRestore();
        Assert.That(vm.File.SaveLocation.Input, Is.EqualTo(@"D:\job.toml"));
    }
    [Test, Wpf]
    public void ログの出力先は初期値から変えたときだけ見せる()
    {
        var vm = Create(null, @"D:\a.exe");
        Assert.That(vm.LogFolder.HasNote, Is.False);
        vm.LogFolder.ChangeCommand.Execute(null); // 取り消した
        Assert.That(vm.Editor.Job.LogDir, Is.EqualTo("logs"));

        _dialogs.LogDirAnswer = @"E:\logs";
        vm.LogFolder.ChangeCommand.Execute(null);
        Assert.That(vm.Editor.Job.LogDir, Is.EqualTo(@"E:\logs"));
        Assert.That(vm.LogFolder.Note, Is.EqualTo(@"ログ: E:\logs"));
        Assert.That(vm.Review.Preview, Does.Contain(@"E:\logs"));

        vm.Editor.UndoCommand.Execute(null);
        Assert.That(vm.Editor.Job.LogDir, Is.EqualTo("logs"));
        Assert.That(vm.LogFolder.HasNote, Is.False);

        vm.Editor.CanEdit = false; // テスト実行中
        Assert.That(vm.LogFolder.ChangeCommand.CanExecute(null), Is.False);
    }

    [Test, Wpf]
    public async Task ログのフォルダーは設定ファイルの場所から探す()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        await vm.LogFolder.OpenCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Errors, Has.Exactly(1).Items);

        _dialogs.File = Path.Combine(dir, "job.toml");
        vm.File.SaveCommand.Execute(null);
        await vm.LogFolder.OpenCommand.ExecuteAsync(null);
        vm.Editor.Job.LogDir = @"E:\logs";
        await vm.LogFolder.OpenCommand.ExecuteAsync(null);
        Assert.That(_folders.Opened, Is.EqualTo([Path.Combine(dir, "logs"), @"E:\logs"]));
    }

    [Test, Wpf]
    public void 最近使ったファイルを新しい順に覚え開けなければ外せる()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        string[] files = [Path.Combine(dir, "1.toml"), Path.Combine(dir, "2.toml")];
        foreach (var f in files)
        {
            _dialogs.File = f;
            vm.File.SaveAsCommand.Execute(null);
        }
        Assert.That(_settings.Settings.RecentFiles, Is.EqualTo([files[1], files[0]]));
        vm.File.OpenRecentCommand.Execute(files[0].ToUpperInvariant());
        Assert.That(vm.Recent.Files, Has.Count.EqualTo(2)); // 大文字小文字の違いは同じファイル

        File.Delete(files[1]);
        vm.File.OpenRecentCommand.Execute(files[1]);
        Assert.That(_dialogs.Errors, Has.Exactly(1).Items);
        Assert.That(_settings.Settings.RecentFiles, Has.Exactly(1).Items);
    }

    [Test, Wpf]
    public async Task 更新の前に変わる行を見せ前の版の控えを残す()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        _dialogs.File = Path.Combine(dir, "job.toml");
        var cmd = Path.Combine(dir, "job.cmd");
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Questions, Is.Empty); // 新しく作るだけなら尋ねない
        var first = _files.Written[cmd];

        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Questions, Is.Empty); // 変わらなければ尋ねず、控えも作らない
        Assert.That(_files.Written.Keys, Does.Not.Contain(cmd + ".bak"));

        vm.Editor.SelectedStep!.Args = "/new";
        _dialogs.Answer = false;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_files.Written[cmd], Is.EqualTo(first));
        Assert.That(_dialogs.Changes.Any(c => c.Kind == DiffKind.Added && c.Text.Contains("/new")), Is.True);

        _dialogs.Answer = true;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_files.Written[cmd], Does.Contain("/new"));
        Assert.That(_files.Written[cmd + ".bak"], Is.EqualTo(first));
        Assert.That(vm.Notice.Message, Does.Contain("job.cmd.bak"));

        _files.Written[cmd] = "echo 手書き";
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_files.Written[cmd + ".original.bak"], Is.EqualTo("echo 手書き"));
    }

    [Test, Wpf]
    public async Task 実行中のcmdは更新せず設定ファイルも保存しない()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        var vm = Create(null, @"D:\a.exe");
        _dialogs.File = Path.Combine(dir, "job.toml");
        _files.InUse = true;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Errors.Single(), Does.Contain("実行中"));
        Assert.That(_files.Written, Is.Empty);
        Assert.That(File.Exists(_dialogs.File), Is.False);

        _files.InUse = false;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_files.Written.Keys, Does.Contain(Path.Combine(dir, "job.cmd")));
    }

    [TestCase(@"D:\job\v1.2", "v1.2.toml と v1.2.cmd")]
    [TestCase(@"D:\job\v1.2.toml", "v1.2.toml と v1.2.cmd")]
    [TestCase(@"D:\job\a.cmd", "a.toml と a.cmd")]
    public async Task 場所の説明には実際にできる名前を出す(string input, string expected)
    {
        _files.Exists = _ => false;
        _files.Folders = path => path == @"D:\job";
        var place = new SaveLocationViewModel(_files) { Input = input };
        Assert.That(place.Hint, Does.Contain(expected));
        Assert.That(expected, Does.StartWith(Path.GetFileName((await place.ReadAsync())!.File)));
    }

    [Test, Wpf]
    public async Task 見つからないパスはcmdが変わるときだけ変わる行と一緒に見せる()
    {
        using var temp = new TempFolder();
        var dir = temp.Path;
        _files.Exists = _ => false;
        var vm = Create(null, @"D:\a.exe");
        _dialogs.File = Path.Combine(dir, "job.toml");
        _dialogs.Answer = false;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Questions.Single(), Does.Contain("見つかりません"));
        Assert.That(_dialogs.Careful, Is.False); // 別のサーバー用のcmdでは、いつも出る
        Assert.That(_files.Written, Is.Empty);
        Assert.That(File.Exists(_dialogs.File), Is.False); // 断ったら設定ファイルも保存しない

        _dialogs.Answer = true;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Questions, Has.Count.EqualTo(2)); // 変わらなければ尋ねない

        vm.Editor.SelectedStep!.Args = "/new";
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.That(_dialogs.Questions, Has.Count.EqualTo(3));
        Assert.That(_dialogs.Questions[2], Does.Contain("見つかりません"));
        Assert.That(_dialogs.Changes.Any(c => c.Text.Contains("/new")), Is.True);
    }

    [Test, Wpf]
    public void 選んだ行の失敗したら中断をまとめて変え1回で元に戻せる()
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        vm.Editor.Job.Steps.Add(new StepViewModel { Name = "見出し" });
        string Stops() => string.Concat(vm.Editor.Job.Steps.Select(s => s.StopOnError ? "o" : "x"));
        Select(vm, 0, 1);
        Assert.That(vm.Steps.ContinueOnErrorCommand.CanExecute(null), Is.False);
        vm.Steps.StopOnErrorCommand.Execute(null);
        Assert.That(Stops(), Is.EqualTo("ooxx"));
        vm.Editor.Commit();

        Select(vm, 0, 1, 2, 3); // 混ざっていれば、どちらにもそろえられる
        Assert.That(vm.Steps.StopOnErrorCommand.CanExecute(null), Is.True);
        vm.Steps.ContinueOnErrorCommand.Execute(null);
        Assert.That(Stops(), Is.EqualTo("xxxx"));
        vm.Editor.UndoCommand.Execute(null);
        Assert.That(Stops(), Is.EqualTo("ooxx"));

        Select(vm, 3); // コメント行には関係ない
        Assert.That(vm.Steps.StopOnErrorCommand.CanExecute(null), Is.False);
    }

    [Test, Wpf]
    public void 選んだ行の有効と無効をまとめて切り替える()
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        string Enabled() => string.Concat(vm.Editor.Job.Steps.Select(s => s.Enabled ? "o" : "x"));
        Select(vm, 0, 2);
        vm.Steps.ToggleEnabledCommand.Execute(null);
        Assert.That(Enabled(), Is.EqualTo("xox"));
        Select(vm, 0, 1);
        vm.Steps.ToggleEnabledCommand.Execute(null);
        Assert.That(Enabled(), Is.EqualTo("oox"));

    }

    [Test, Wpf]
    public void 編集中の内容を控え保存するか捨てると消す()
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".toml");
        try
        {
            var vm = Create();
            Assert.That(_drafts.Current, Is.Null);
            AddComment(vm);
            vm.Editor.Commit();
            Assert.That(_drafts.Current!.Text, Does.Contain("コメント"));

            _dialogs.File = file;
            vm.File.SaveCommand.Execute(null);
            Assert.That(_drafts.Current, Is.Null);

            AddComment(vm);
            Assert.That(vm.ConfirmClose(), Is.False); // 閉じるのをやめた
            Assert.That(_drafts.Current!.File, Is.EqualTo(file));
            _dialogs.SaveAnswer = false;
            Assert.That(vm.ConfirmClose(), Is.True);
            Assert.That(_drafts.Current, Is.Null);
        }
        finally { File.Delete(file); }
    }

    [Test, Wpf]
    public void 残っていた控えを復元すると未保存として続けられる()
    {
        var old = Create(null, @"D:\a.exe");
        old.Editor.Commit();
        _drafts.Abandoned.Add(new("1", _drafts.Current! with { File = @"D:\job.toml" }, DateTime.Now));

        var vm = Create();
        _dialogs.RestoreAnswer = null;
        vm.Drafts.OfferRestore();
        Assert.That(_drafts.Abandoned, Has.Exactly(1).Items); // あとで決める

        _dialogs.RestoreAnswer = true;
        vm.Drafts.OfferRestore();
        Assert.That(Names(vm), Is.EqualTo("a"));
        Assert.That(vm.File.Title, Is.EqualTo("● job.toml - CmdBuilder"));
        Assert.That(vm.File.Title, Does.Contain("job.toml"));
        Assert.That(_drafts.Abandoned, Is.Empty);
        Assert.That(_drafts.Current, Is.Not.Null); // 復元した内容も控える
    }

    [TestCase(@"\\sv\share\a.exe", @"\\sv\share", @"\a.exe")]
    [TestCase("a.exe", "", "a.exe")]
    [TestCase("", "", "")]
    public void 一覧に出すパスをフォルダーとexeの名前に分ける(string path, string folder, string file)
    {
        var step = new StepViewModel { Path = path };
        Assert.That((step.PathFolder, step.PathFile), Is.EqualTo((folder, file)));
    }
}
