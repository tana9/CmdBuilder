using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Domain.Generation;
using CmdBuilder.Presentation.Services;
using CmdBuilder.Presentation.ViewModels;

using Microsoft.Extensions.DependencyInjection;

using Xunit;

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

    private static async Task InTempFolder(Func<string, Task> body)
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try { await body(dir); }
        finally { Directory.Delete(dir, true); }
    }

    private static string Names(MainViewModel vm) => string.Concat(vm.Editor.Job.Steps.Select(s => s.Name));

    [Fact]
    public void 追加と並べ替えと削除で選択がついてくる() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        Assert.Equal("abc", Names(vm));
        Assert.Equal("c", vm.Editor.SelectedStep!.Name);

        vm.Steps.MoveUpCommand.Execute(null);
        Assert.Equal("acb", Names(vm));
        Assert.Equal("c", vm.Editor.SelectedStep.Name);

        vm.Steps.Drop([vm.Editor.Job.Steps[0]], 3);
        Assert.Equal("cba", Names(vm));
        vm.Steps.Drop([vm.Editor.SelectedStep], 0);
        Assert.Equal("acb", Names(vm));

        vm.Steps.DeleteCommand.Execute(null);
        Assert.Equal("cb", Names(vm));
        Assert.Equal("c", vm.Editor.SelectedStep.Name);
        return Task.CompletedTask;
    });

    [Fact]
    public void 元に戻すとやり直しで内容が戻る() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe");
        vm.Editor.UndoCommand.Execute(null);
        Assert.Empty(vm.Editor.Job.Steps);
        Assert.Null(vm.Editor.SelectedStep);
        Assert.Equal("無題 - CmdBuilder", vm.File.Title);

        vm.Editor.RedoCommand.Execute(null);
        Assert.Equal("a", vm.Editor.SelectedStep!.Name);
        Assert.Equal("● 無題 - CmdBuilder", vm.File.Title);
        return Task.CompletedTask;
    });

    [Fact]
    public void 入力が落ち着くとプレビューと問題に反映する() => Ui.Run(async () =>
    {
        var vm = Create(null, @"D:\a.exe");
        vm.Editor.SelectedStep!.Args = "/x \"abc";
        for (var i = 0; i < 100 && !vm.Review.Issues.Any(x => x.IsError); i++) await Task.Delay(50);
        Assert.Contains("\"%CB_EXE%\" /x", vm.Review.Preview);
        var issue = Assert.Single(vm.Review.Issues, x => x.IsError);

        AddComment(vm);
        vm.Review.GoToIssueCommand.Execute(issue);
        Assert.Equal("a", vm.Editor.SelectedStep!.Name);
    });

    [Theory]
    [InlineData("処理A", "処理A", "", "")]
    [InlineData("処理A\r\n補足1\r\n補足2", "処理A", "補足1", "補足1\n補足2")]
    [InlineData("処理A\r\n", "処理A", "", "")]
    [InlineData("\r\n", "(名前なし)", "", "")]
    public void 名前の1行目を見出しにし2行目からを補足にする(string name, string title, string note, string notes)
    {
        var step = new StepViewModel { Name = name };
        Assert.Equal((name, title, note, notes), (step.Name, step.ListName, step.Note, step.Notes)); // 入力の途中の改行は消さない
    }

    [Fact]
    public void 落とした場所とファイルの種類で受け取り方を変える() => Ui.Run(() => InTempFolder(dir =>
    {
        var vm = Create(null, @"D:\a.exe");
        _files.Folders = path => path == dir;
        bool Can(DropArea area, params string[] files) => vm.DropCommand.CanExecute(new DroppedFiles(files, area));
        foreach (var area in Enum.GetValues<DropArea>()) Assert.True(Can(area, @"D:\job.toml") && Can(area, dir));
        Assert.Equal((false, true), (Can(DropArea.Other, "b.exe"), Can(DropArea.Other, "b.cmd")));
        Assert.Equal((false, false), (Can(DropArea.StepList, "b.exe"), Can(DropArea.StepList, "b.cmd"))); // 位置が分かる一覧に任せる
        Assert.Equal((true, true, false), (Can(DropArea.ExeFile, "b.exe"), Can(DropArea.ExeFile, "b.cmd"), Can(DropArea.ExeFile, "b.txt")));
        Assert.False(Can(DropArea.ExeFile, "b.exe", "c.exe"));

        vm.DropCommand.Execute(new DroppedFiles([@"D:\b.bat"], DropArea.ExeFile));
        Assert.Equal(@"D:\b.bat", Assert.Single(vm.Editor.Job.Steps).Path);

        vm.Editor.CanEdit = false; // 実行中
        Assert.False(Can(DropArea.Other, @"D:\job.toml"));
        return Task.CompletedTask;
    }));

    [Fact]
    public void 行を選ぶと生成されるcmdのその部分を示す() => Ui.Run(async () =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe");
        vm.Editor.Commit();
        var reveals = 0;
        vm.Review.RevealRequested += (_, _) => reveals++;
        string First() => vm.Review.Preview.Split("\r\n")[vm.Review.SelectedLines!.First];

        vm.Editor.SelectAt(0);
        Assert.Equal(("rem [1] a", 1), (First(), reveals));
        vm.Editor.SelectedStep!.Args = "/x"; // 編集では、見ている所を動かさない
        vm.Editor.Commit();
        Assert.Equal(1, reveals);

        vm.Editor.SelectedStep!.Name += "\n補足";
        vm.Editor.SelectAt(1);
        Assert.Equal(("rem [2] b", 2), (First(), reveals));
        vm.Editor.Commit(); // 前の行が増えて位置がずれたら、見失わないようにする
        Assert.Equal(("rem [2] b", 3), (First(), reveals));

        AddComment(vm); // 追加した行は、cmdに入ってから示す
        await Until(() => vm.Review.SelectedLines != null && First() == $"rem ■ {vm.Editor.SelectedStep!.Name}".TrimEnd());
        Assert.Equal(4, reveals);

        vm.Editor.Show(Samples.JobOf(Samples.Exe("x"))); // 開いた直後は、先頭の「処理の流れ」を見せたままにする
        Assert.Equal(("rem [1] x", 4), (First(), reveals));
        vm.Editor.Show(new Job());
        Assert.Null(vm.Review.SelectedLines);
    });

    [Fact]
    public void ファイルの確認を待つ間も分かる問題を先に出す() => Ui.Run(async () =>
    {
        using var answer = new ManualResetEventSlim();
        _files.Exists = _ => { answer.Wait(TimeSpan.FromSeconds(20)); return false; };
        var vm = Create(null, @"D:\a.exe", "b.exe");
        try
        {
            await Until(() => vm.Review.IsChecking);
            Assert.Equal("問題 (エラー 1) ファイルを確認中...", vm.Review.IssueSummary);
            Assert.True(vm.Editor.Job.Steps[1].Issues.HasError);
            Assert.False(vm.Editor.Job.Steps[0].Issues.HasWarning);
        }
        finally { answer.Set(); }
        await Until(() => !vm.Review.IsChecking);
        Assert.Equal("問題 (エラー 1・注意 1)", vm.Review.IssueSummary);
        Assert.Equal((1, 1), (vm.Review.ErrorCount, vm.Review.WarningCount));
        Assert.Equal([Severity.Error, Severity.Warning], vm.Review.Issues.Select(i => i.Severity)); // 大事なものを上に出す
        Assert.True(vm.Editor.Job.Steps[0].Issues.HasWarning);
    });

    [Fact]
    public void 問題を行と入力欄に分けて出し直すと消える() => Ui.Run(async () =>
    {
        var vm = Create(null, @"D:\a.exe");
        var step = vm.Editor.SelectedStep!;
        step.Args = "a&b";
        step.WorkDir = "%X%";
        await Until(() => step.Issues.HasError);
        Assert.False(step.Issues.Args!.IsError);
        Assert.True(step.Issues.WorkDir!.IsError);
        Assert.Null(step.Issues.Path);
        Assert.Null(step.Issues.TestArgs); // 空なだけなら印を付けない

        Assert.True(vm.Review.HasIssues);
        vm.SelectedTab = 1;
        (step.Args, step.WorkDir) = ("", "");
        await Until(() => step.Issues.Summary == "");
        Assert.False(step.Issues.HasWarning);
        Assert.False(vm.Review.HasIssues);
        Assert.Equal(0, vm.SelectedTab); // 消えたタブを選んだままにしない
    });

    [Fact]
    public void 更新の注意は本番のcmdに関わるときだけ出す() => Ui.Run(() => InTempFolder(async dir =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe");
        vm.Editor.Job.Steps[0].Enabled = false;
        (vm.Editor.Job.Steps[1].Args, vm.Editor.Job.Steps[1].TestArgs) = ("/x", "/x"); // 本番と同じ
        _dialogs.File = Path.Combine(dir, "out.toml");
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Empty(_dialogs.Questions);
        Assert.Single(_files.Written);

        vm.Editor.Job.Steps.Add(new StepViewModel { Name = Step.UnreadMark + "copy a b" });
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        var question = Assert.Single(_dialogs.Questions); // 注意点と変わる行を1回で見せる
        Assert.Contains("copy a b", question);
        Assert.Contains("無効のステップ 1件: a", question);
        Assert.DoesNotContain("テスト引数", question);
        Assert.NotEmpty(_dialogs.Changes);
        Assert.True(_dialogs.Careful);
    }));

    [Fact]
    public void テストの確認に引数が空か本番と同じ行を出す() => Ui.Run(async () =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        vm.Editor.Job.Steps[1].Args = "/prod";
        (vm.Editor.Job.Steps[2].Args, vm.Editor.Job.Steps[2].TestArgs) = ("/x", "/x");
        await vm.Tests.TestAllCommand.ExecuteAsync(null);
        var question = Assert.Single(_dialogs.Questions);
        Assert.Contains("a: テスト引数が空なので、引数なしで動きます(本番と同じ)\n", question);
        Assert.Contains("b: テスト引数が空なので、引数なしで動きます\n", question);
        Assert.Contains("c: テスト引数が本番と同じです", question);
    });

    [Fact]
    public void 本番の引数でも確かめてから実行できる() => Ui.Run(async () =>
    {
        var runner = new FakeRunner();
        var vm = Create(runner, @"D:\a.exe", @"D:\b.exe");
        (vm.Editor.Job.Steps[0].Args, vm.Editor.Job.Steps[0].TestArgs) = ("/prod", "/test \"閉じ忘れ");
        vm.Editor.Job.Steps[0].Enabled = false;
        Select(vm, 0);
        _dialogs.Answer = false;
        await vm.Tests.RunSelectedCommand.ExecuteAsync(null);
        Assert.Null(runner.Content);
        var question = Assert.Single(_dialogs.Questions);
        Assert.Contains("本番の引数で", question);
        Assert.Contains(@"D:\a.exe /prod", question);
        Assert.Contains("a: 無効にしている行です", question);
        Assert.DoesNotContain("テスト引数", question);

        _dialogs.Answer = true;
        await vm.Tests.RunSelectedCommand.ExecuteAsync(null);
        Assert.Contains("\"%CB_EXE%\" /prod\r\n", runner.Content);
        Assert.DoesNotContain("/test", runner.Content);

        await vm.Tests.RunAllCommand.ExecuteAsync(null);
        Assert.Contains("b.exe", runner.Content);
        Assert.DoesNotContain("a.exe", runner.Content);
    });

    [Fact]
    public void 使えなくなった終了コードの指定があれば開いたときに知らせる() => Ui.Run(() => InTempFolder(dir =>
    {
        var file = Path.Combine(dir, "job.toml");
        File.WriteAllText(file, "[[step]]\nname = 'a'\npath = 'D:\\a.exe'\nsuccess_codes = [0, 1]\n");
        Create().File.Open(file);
        Assert.Contains("a: 0, 1", Assert.Single(_dialogs.Infos));
        return Task.CompletedTask;
    }));

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++) await Task.Delay(25);
        Assert.True(condition());
    }

    [Fact]
    public void ネットワークドライブは確認してUNCにする() => Ui.Run(() =>
    {
        Assert.Equal(@"\\sv\share\a.exe", Create(null, @"Z:\a.exe").Editor.SelectedStep!.Path);
        _dialogs.Answer = false;
        Assert.Equal(@"Z:\a.exe", Create(null, @"Z:\a.exe").Editor.SelectedStep!.Path);
        return Task.CompletedTask;
    });

    [Fact]
    public void 貼り付けた複数行のパスを選択行の次に追加する() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\z.exe");
        vm.Editor.SelectedStep = vm.Editor.Job.Steps[0];
        _clipboard.Text = "\"D:\\my app\\b.exe\"\r\n\r\n  D:\\c.BAT  \n";
        vm.Steps.PasteCommand.Execute(null);
        Assert.Equal("abcz", Names(vm));
        Assert.Equal(@"D:\my app\b.exe", vm.Editor.Job.Steps[1].Path);
        Assert.Equal(@"D:\c.BAT", vm.Editor.SelectedStep!.Path);
        Assert.Empty(_dialogs.Errors);
        return Task.CompletedTask;
    });

    [Fact]
    public void コピーしたファイルは文字より優先して貼り付ける() => Ui.Run(() =>
    {
        var vm = Create();
        _clipboard.Files = [@"D:\a.exe"];
        _clipboard.Text = @"D:\b.exe";
        vm.Steps.PasteCommand.Execute(null);
        Assert.Equal("a", Names(vm));
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData("")]
    [InlineData("ただの文章")]
    public void パスでないものの貼り付けは断る(string text) => Ui.Run(() =>
    {
        var vm = Create();
        _clipboard.Text = text;
        vm.Steps.PasteCommand.Execute(null);
        Assert.Empty(vm.Editor.Job.Steps);
        Assert.Single(_dialogs.Errors);
        return Task.CompletedTask;
    });

    [Fact]
    public void 実行ファイル欄に貼った引用符は外す()
        => Assert.Equal(@"D:\my app\a.exe", new StepViewModel { Path = "\"D:\\my app\\a.exe\"" }.Path);

    [Fact]
    public void 対象外のファイルのドロップは断る() => Ui.Run(() =>
    {
        var vm = Create();
        vm.DropFiles([@"D:\a.bat", @"D:\b.txt"], 0);
        Assert.Equal("a", Names(vm));
        Assert.Single(_dialogs.Errors);
        return Task.CompletedTask;
    });

    [Fact]
    public void 保存すると未保存の印が消え開き直せる() => Ui.Run(() =>
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var vm = Create(null, @"D:\a.exe");
            _dialogs.File = Path.Combine(dir, "job.toml");
            vm.File.SaveCommand.Execute(null);
            Assert.Equal("job.toml - CmdBuilder", vm.File.Title);
            vm.File.NewCommand.Execute(null);
            Assert.Empty(_dialogs.Questions);
            Assert.Empty(vm.Editor.Job.Steps);
            vm.File.OpenCommand.Execute(null);
            Assert.Equal("a", Names(vm));
        }
        finally { Directory.Delete(dir, true); }
        return Task.CompletedTask;
    });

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
        Assert.Contains(from, text);
        File.WriteAllText(file, text.Replace(from, to));
    }

    [Fact]
    public void ほかで変わった設定ファイルを読み込み直し元に戻せる() => Ui.Run(() => InTempFolder(async dir =>
    {
        var (vm, _) = await EditOutside(dir);
        _dialogs.IsOpen = true; // 確認画面を閉じるまで待つ
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.Equal("a", Names(vm));

        _dialogs.IsOpen = false;
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.Equal("b", Names(vm));
        Assert.Equal("job.toml - CmdBuilder", vm.File.Title);
        Assert.Empty(_dialogs.Questions);
        Assert.Contains("読み込みました", vm.Notice.Message);

        vm.Editor.UndoCommand.Execute(null);
        Assert.Equal("a", Names(vm));
        Assert.StartsWith("●", vm.File.Title);
    }));

    [Theory]
    [InlineData(true, "b")]
    [InlineData(false, "a")]
    public void 未保存の変更があればどちらを残すか尋ねる(bool reload, string name) => Ui.Run(() => InTempFolder(async dir =>
    {
        var (vm, file) = await EditOutside(dir, vm => vm.Editor.SelectedStep!.Args = "/x");
        _dialogs.Answer = reload;
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        await vm.Outside.CheckCommand.ExecuteAsync(null); // 一度答えたら、もう尋ねない
        Assert.Single(_dialogs.Questions);
        Assert.Equal(name, Names(vm));
        Assert.Equal(!reload, vm.File.Title.StartsWith('●'));

        await vm.File.SaveCommand.ExecuteAsync(null);
        Assert.Single(_dialogs.Questions);
        Assert.Contains($"name = '{name}'", File.ReadAllText(file));
    }));

    [Fact]
    public void コメントだけの変更では尋ねず画面の変更も残す() => Ui.Run(() => InTempFolder(async dir =>
    {
        var vm = Create(null, @"D:\a.exe");
        _dialogs.File = Path.Combine(dir, "job.toml");
        await vm.File.SaveCommand.ExecuteAsync(null);
        vm.Editor.SelectedStep!.Args = "/x";
        File.AppendAllText(_dialogs.File, "\n# メモ\n");
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.Equal("/x", vm.Editor.SelectedStep.Args);
        Assert.StartsWith("●", vm.File.Title);
        Assert.Empty(_dialogs.Questions);
    }));

    [Fact]
    public void 書き方に誤りがあれば画面を残して1回だけ知らせる() => Ui.Run(() => InTempFolder(async dir =>
    {
        var (vm, file) = await EditOutside(dir);
        var good = File.ReadAllText(file);
        File.WriteAllText(file, good + "\n[[step");
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.Contains("TOMLの書式", Assert.Single(_dialogs.Errors));
        Assert.Equal("a", Names(vm));

        File.WriteAllText(file, good);
        await vm.Outside.CheckCommand.ExecuteAsync(null);
        Assert.Equal("b", Names(vm));
    }));

    [Fact]
    public void ほかで変わった設定ファイルは確認なしに上書きしない() => Ui.Run(() => InTempFolder(async dir =>
    {
        var (vm, file) = await EditOutside(dir);
        _dialogs.Answer = false;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Contains("ほかで変更されています", _dialogs.Questions[^1]);
        Assert.Contains("name = 'b'", File.ReadAllText(file));
        Assert.Empty(_files.Written);

        _dialogs.Answer = true;
        await vm.File.SaveCommand.ExecuteAsync(null);
        Assert.Contains("name = 'a'", File.ReadAllText(file));
    }));

    [Fact]
    public void 控えから戻したあともほかでの変更に気づく() => Ui.Run(() => InTempFolder(async dir =>
    {
        await EditOutside(dir, vm => { vm.Editor.SelectedStep!.Args = "/x"; vm.Editor.Commit(); });
        _drafts.Abandoned.Add(new("1", _drafts.Current!, DateTime.Now));
        var next = Create();
        next.Drafts.OfferRestore();
        Assert.Equal("a", Names(next));
        await next.Outside.CheckCommand.ExecuteAsync(null);
        Assert.Equal("b", Names(next));
        Assert.Contains("どちらを使いますか", _dialogs.Questions[^1]);
    }));

    [Fact]
    public void 設定ファイルを選んだ状態でフォルダーを開く() => Ui.Run(() => InTempFolder(async dir =>
    {
        OnlyFolder(dir);
        var vm = Create(null, @"D:\a.exe");
        await vm.JobFolder.OpenCommand.ExecuteAsync(null);
        Assert.Contains("先に保存", Assert.Single(_dialogs.Errors));

        // 場所を決めただけなら、フォルダーだけを開く
        var file = Path.Combine(dir, "job.toml");
        vm.File.SaveLocation.Input = file;
        await vm.File.ApplyLocationCommand.ExecuteAsync(null);
        await vm.JobFolder.OpenCommand.ExecuteAsync(null);
        Assert.Equal([dir], _folders.Opened);
        Assert.Empty(_folders.Selected);

        await vm.File.SaveCommand.ExecuteAsync(null);
        vm.Editor.SelectedStep!.Args = "/x";
        vm.Editor.Commit();
        await vm.JobFolder.OpenCommand.ExecuteAsync(null);
        Assert.Equal([file], _folders.Selected);
        Assert.True(vm.File.IsDirty); // 開くだけなので、保存も確認もしない
        Assert.Empty(_dialogs.Questions);
    }));
    [Fact]
    public void 保存の確認を取り消すと閉じない() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe");
        Assert.False(vm.ConfirmClose());
        _dialogs.SaveAnswer = false;
        Assert.True(vm.ConfirmClose());
        return Task.CompletedTask;
    });

    [Fact]
    public void エラーがなければcmdを更新する() => Ui.Run(() => InTempFolder(async dir =>
    {
        var vm = Create(null, "a.exe");
        _dialogs.File = Path.Combine(dir, "out.toml");
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Empty(_files.Written);
        Assert.False(File.Exists(_dialogs.File));
        Assert.Contains("絶対パス", Assert.Single(_dialogs.Errors));

        vm.Editor.SelectedStep!.Path = @"D:\a.exe";
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Contains("\"CB_EXE=D:\\a.exe\"", _files.Written[Path.Combine(dir, "out.cmd")]);
        Assert.Contains("out.cmd", vm.Notice.Message);
        Assert.Empty(_dialogs.Infos);
    }));

    [Fact]
    public void 設定ファイルを落として開きexeを足して同じ場所のcmdを更新する() => Ui.Run(async () =>
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var toml = Path.Combine(dir, "サンプル.toml");
            var cmd = Path.Combine(dir, "サンプル.cmd");
            _dialogs.File = toml;
            await Create(null, @"D:\a.exe").Output.UpdateCmdCommand.ExecuteAsync(null); // 未保存なら保存先を尋ねる
            Assert.Contains("a.exe", _files.Written[cmd]);

            _dialogs.File = null; // 2回目からは尋ねない
            var vm = Create();
            vm.DropFiles([toml], 0);
            Assert.Equal("a", Names(vm));
            vm.DropFiles([@"D:\b.exe"], 1);
            await vm.Output.UpdateCmdCommand.ExecuteAsync(null);

            Assert.Contains("b.exe", _files.Written[cmd]);
            Assert.Contains("b.exe", File.ReadAllText(toml));
            Assert.Equal("サンプル.toml - CmdBuilder", vm.File.Title);
            Assert.Empty(_dialogs.Errors);
        }
        finally { Directory.Delete(dir, true); }
    });

    [Fact]
    public void 生成したcmdを落とすか開くと対の設定ファイルを開く() => Ui.Run(() => InTempFolder(async dir =>
    {
        var cmd = Path.Combine(dir, "job.cmd");
        _dialogs.File = Path.Combine(dir, "job.toml");
        await Create(null, @"D:\a.exe").Output.UpdateCmdCommand.ExecuteAsync(null);

        var vm = Create();
        vm.DropFiles([cmd], 0);
        Assert.Equal("a", Names(vm));
        Assert.Equal("job.toml - CmdBuilder", vm.File.Title);
        Assert.Contains("job.cmd の元の設定ファイル", vm.Notice.Message);

        vm = Create();
        _dialogs.File = cmd;
        vm.File.OpenCommand.Execute(null);
        Assert.Equal("job.toml - CmdBuilder", vm.File.Title);
        Assert.Empty(_dialogs.Questions);
        Assert.Empty(_dialogs.Errors);
    }));

    [Fact]
    public void 手書きのcmdの隣に設定ファイルがあればどちらを開くか選べる() => Ui.Run(() => InTempFolder(dir =>
    {
        var (toml, cmd) = (Path.Combine(dir, "job.toml"), Path.Combine(dir, "job.cmd"));
        Assert.True(Create(null, @"D:\a.exe").File.SaveTo(toml));
        _files.Written[cmd] = @"D:\b.exe";
        var vm = Create();
        _dialogs.CmdAnswer = CmdUse.OpenJob;
        vm.DropFiles([cmd], 0);
        Assert.Equal(toml, _dialogs.OfferedJob);
        Assert.Equal("a", Names(vm));

        _dialogs.CmdAnswer = CmdUse.Read;
        vm.DropFiles([cmd], 0);
        Assert.Equal("b", Names(vm));

        _files.Exists = _ => false;
        _dialogs.CmdAnswer = null;
        vm.DropFiles([cmd], 0);
        Assert.Null(_dialogs.OfferedJob);
        return Task.CompletedTask;
    }));

    [Fact]
    public void 手書きのcmdを落として中身を読み取る() => Ui.Run(() =>
    {
        _files.Written[@"D:\サンプル.cmd"] = "D:\\a.exe /x\r\ncopy a b\r\nD:\\b.exe";
        var vm = Create();
        _dialogs.CmdAnswer = CmdUse.Read;
        vm.DropFiles([@"D:\サンプル.cmd"], 0);
        Assert.Equal(3, vm.Editor.Job.Steps.Count);
        Assert.Equal("● 無題 - CmdBuilder", vm.File.Title); // 未保存として扱う
        Assert.Contains("copy a b", vm.Import.Summary);
        Assert.Empty(_dialogs.Infos);
        Assert.Equal(3, vm.SelectedTab);
        vm.Editor.UndoCommand.Execute(null);
        Assert.Equal(3, vm.Editor.Job.Steps.Count);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(CmdUse.AddLine, 1)]
    [InlineData(null, 0)]
    public void 落としたcmdは呼び出す1行にもできる(CmdUse? answer, int count) => Ui.Run(() =>
    {
        var vm = Create();
        _dialogs.CmdAnswer = answer;
        vm.DropFiles([@"D:\サンプル.cmd"], 0);
        Assert.Equal(count, vm.Editor.Job.Steps.Count);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData("copy a b")]
    [InlineData(null)]
    public void 読み取れないcmdでは今のジョブを残す(string? content) => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe");
        _files.Exists = _ => false; // 対になる設定ファイルが無い
        _files.Written[@"D:\x.cmd"] = content ?? CmdGenerator.Generate(vm.Editor.Job.ToModel());
        _dialogs.CmdAnswer = CmdUse.Read;
        _dialogs.SaveAnswer = false;
        vm.DropFiles([@"D:\x.cmd"], 0);
        Assert.Equal("a", Names(vm));
        Assert.Single(_dialogs.Errors);
        return Task.CompletedTask;
    });

    [Fact]
    public void 自作のcmdは確認なしに上書きしない() => Ui.Run(async () =>
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var vm = Create(null, @"D:\a.exe");
            vm.Editor.SelectedStep!.TestArgs = "/t"; // ほかの注意点をなくす
            _dialogs.File = Path.Combine(dir, "job.toml");
            var cmd = Path.Combine(dir, "job.cmd");
            _files.Written[cmd] = "echo 手書き";
            _dialogs.Answer = false;
            await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
            Assert.Contains("上書き", Assert.Single(_dialogs.Questions));
            Assert.Equal("echo 手書き", _files.Written[cmd]);
            Assert.False(File.Exists(_dialogs.File));
        }
        finally { Directory.Delete(dir, true); }
    });

    [Fact]
    public void エラーがあれば設定ファイルもcmdも更新しない() => Ui.Run(async () =>
    {
        var vm = Create(null, "a.exe");
        _dialogs.File = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".toml");
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Single(_dialogs.Errors);
        Assert.Empty(_files.Written);
        Assert.False(File.Exists(_dialogs.File));
    });

    [Fact]
    public void テスト実行の結果が行とログに出る() => Ui.Run(async () =>
    {
        var runner = new FakeRunner("##CMDBUILDER## START 0", "hello##CMDBUILDER## OK 0 0", "##CMDBUILDER## START 1");
        var vm = Create(runner, @"D:\a.exe", @"D:\b.exe");
        List<string> log = [];
        vm.Tests.LogAppended += log.Add;


        foreach (var s in vm.Editor.Job.Steps) s.TestArgs = "/test";
        var run = vm.Tests.TestAllCommand.ExecuteAsync(null);
        Assert.False(vm.Steps.DeleteCommand.CanExecute(null));
        Assert.True(vm.Tests.CancelRunCommand.CanExecute(null));
        await run;

        Assert.Contains("\"%CB_EXE%\" /test", runner.Content);
        Assert.StartsWith("✓ 成功 (0) ", vm.Editor.Job.Steps[0].Status);
        Assert.Equal("中断", vm.Editor.Job.Steps[1].Status);
        Assert.StartsWith("実行終了: 成功 1・未完了 1", vm.Tests.Progress.Text);
        Assert.Equal((1, 2), (vm.Tests.Progress.Done, vm.Tests.Progress.Total));
        Assert.Equal(["---- テスト引数で実行 ----", "hello", "---- 実行が終わりました (終了コード 0) ----"], log);
        Assert.True(vm.Steps.DeleteCommand.CanExecute(null));

        vm.Editor.UndoCommand.Execute(null); // 行が作り直され、結果も消える
        Assert.Equal("", vm.Tests.Progress.Text);
    });

    private static void Select(MainViewModel vm, params int[] rows)
        => vm.Editor.Select([.. rows.Select(i => vm.Editor.Job.Steps[i])]);

    [Fact]
    public void 選んだ複数の行をまとめて動かす() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe", @"D:\d.exe");
        // 画面のボタンと同じく、知らせを受けたその場で押せるかを調べる
        foreach (var c in new[] { vm.Steps.MoveUpCommand, vm.Steps.MoveDownCommand, vm.Steps.DeleteCommand, vm.Steps.DuplicateCommand })
            c.CanExecuteChanged += (_, _) => c.CanExecute(null);
        Select(vm, 1, 3);
        Assert.False(vm.Steps.MoveDownCommand.CanExecute(null)); // 末尾の行を含む
        Assert.Contains("2行を選んでいます", vm.Editor.SelectionNote);
        vm.Steps.MoveUpCommand.Execute(null);
        Assert.Equal("badc", Names(vm));
        Assert.False(vm.Steps.MoveUpCommand.CanExecute(null));
        vm.Steps.MoveDownCommand.Execute(null);
        Assert.Equal("abcd", Names(vm));

        vm.Steps.Drop([vm.Editor.Job.Steps[3], vm.Editor.Job.Steps[0]], 2);
        Assert.Equal("badc", Names(vm));
        Assert.Equal("ad", string.Concat(vm.Editor.SelectedSteps.Select(x => x.Name)));

        vm.Steps.DuplicateCommand.Execute(null);
        Assert.Equal("badadc", Names(vm));
        vm.Steps.DeleteCommand.Execute(null);
        Assert.Equal("badc", Names(vm));
        Assert.Equal("c", Assert.Single(vm.Editor.SelectedSteps).Name);
        return Task.CompletedTask;
    });

    [Fact]
    public void 複製した行を直しても元の行は変わらない() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe");
        var original = vm.Editor.SelectedStep!;
        (original.Args, original.Enabled) = ("/x", false);
        vm.Steps.DuplicateCommand.Execute(null);
        Assert.Equal(("/x", false), (vm.Editor.SelectedStep!.Args, vm.Editor.SelectedStep.Enabled));
        vm.Editor.SelectedStep.Args = "/y";
        Assert.Equal("/x", original.Args);
        return Task.CompletedTask;
    });

    [Fact]
    public void 対象がない操作は押せない() => Ui.Run(() =>
    {
        var vm = Create();
        System.Windows.Input.ICommand[] commands = [vm.Editor.UndoCommand, vm.Editor.RedoCommand, vm.Steps.DuplicateCommand,
            vm.Steps.MoveUpCommand, vm.Steps.MoveDownCommand, vm.Steps.DeleteCommand,
            vm.Tests.TestAllCommand, vm.Tests.TestSelectedCommand];
        Assert.DoesNotContain(commands, c => c.CanExecute(null));

        AddComment(vm);
        Assert.True(vm.Editor.UndoCommand.CanExecute(null));
        Assert.True(vm.Steps.DeleteCommand.CanExecute(null));
        Assert.False(vm.Tests.TestAllCommand.CanExecute(null)); // コメントだけ

        vm.Editor.UndoCommand.Execute(null);
        Assert.False(vm.Editor.UndoCommand.CanExecute(null));
        Assert.True(vm.Editor.RedoCommand.CanExecute(null));
        return Task.CompletedTask;
    });

    [Fact]
    public void 選んだ行だけをテストする() => Ui.Run(async () =>
    {
        var runner = new FakeRunner();
        var vm = Create(runner, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        foreach (var s in vm.Editor.Job.Steps) s.TestArgs = "/t";
        Select(vm); // 選択を外す
        Assert.False(vm.Tests.TestSelectedCommand.CanExecute(null));
        Assert.True(vm.Tests.TestAllCommand.CanExecute(null));
        Select(vm, 0, 2);
        await vm.Tests.TestSelectedCommand.ExecuteAsync(null);
        Assert.Contains("a.exe", runner.Content);
        Assert.DoesNotContain("b.exe", runner.Content);
        Assert.Contains("c.exe", runner.Content);
    });

    [Fact]
    public void 取り込んだ後の保存先は元のcmdのフォルダーから始まる() => Ui.Run(() =>
    {
        _files.Written[@"D:\作業\サンプル.cmd"] = "D:\\a.exe";
        var vm = Create();
        _dialogs.CmdAnswer = CmdUse.Read;
        vm.DropFiles([@"D:\作業\サンプル.cmd"], 0);
        vm.File.SaveCommand.Execute(null); // 保存先は選ばずに閉じる
        Assert.Equal(("サンプル", @"D:\作業"), (_dialogs.FileName, _dialogs.Directory));

        _dialogs.SaveAnswer = false;
        vm.File.NewCommand.Execute(null);
        Assert.False(vm.Import.HasSummary);
        Assert.Equal(0, vm.SelectedTab);
        vm.File.SaveCommand.Execute(null);
        Assert.Equal("", _dialogs.Directory);
        return Task.CompletedTask;
    });

    [Fact]
    public void 共有フォルダーのexeは保存するとcmdからの相対パスになる() => Ui.Run(() => InTempFolder(async dir =>
    {
        var share = @"\\localhost\" + dir.Replace(':', '$'); // 実際に書ける共有の代わりに、比べるときだけ使う
        _files.Unc = path => path.StartsWith(dir) ? share + path[dir.Length..] : null;
        Directory.CreateDirectory(Path.Combine(dir, "jobs"));
        var vm = Create(null, share + @"\bin\a.exe", @"D:\other\b.exe");
        vm.Editor.Job.Steps[0].WorkDir = share + @"\data";
        _dialogs.File = Path.Combine(dir, "jobs", "job.toml");
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Equal([@"..\bin\a.exe", @"D:\other\b.exe"], vm.Editor.Job.Steps.Select(s => s.Path));
        Assert.Equal(@"..\data", vm.Editor.Job.Steps[0].WorkDir);
        Assert.Contains(@"CB_EXE=%~dp0..\bin\a.exe", _files.Written[Path.Combine(dir, "jobs", "job.cmd")]);
        Assert.Equal(_files.Written[Path.Combine(dir, "jobs", "job.cmd")], vm.Review.Preview);
        Assert.False(vm.File.Title.StartsWith('●'));

        // 保存したあとに足したものは、はじめから相対パスになる
        vm.Steps.AddRowCommand.Execute(null);
        _dialogs.File = Path.Combine(dir, "jobs", "c.exe");
        vm.Steps.BrowseExeCommand.Execute(null);
        Assert.Equal(("c", "c.exe"), (vm.Editor.SelectedStep!.Name, vm.Editor.SelectedStep.Path));

        // 別の場所に保存しても、同じexeを指す
        Directory.CreateDirectory(Path.Combine(dir, "x", "y"));
        _dialogs.File = Path.Combine(dir, "x", "y", "job.toml");
        vm.File.SaveAsCommand.Execute(null);
        Assert.Equal([@"..\..\bin\a.exe", @"D:\other\b.exe", @"..\..\jobs\c.exe"], vm.Editor.Job.Steps.Select(s => s.Path));
        Assert.False(vm.Editor.UndoCommand.CanExecute(null)); // 前の場所が基準の相対パスには戻さない
    }));

    [Fact]
    public void 直せる絶対パスがあるときだけ相対パスにするボタンを出す() => Ui.Run(() => InTempFolder(dir =>
    {
        var vm = Create(null, @"D:\a.exe");
        Assert.False(vm.Paths.HasAbsolutePaths);
        _dialogs.File = Path.Combine(dir, "job.toml");
        vm.File.SaveCommand.Execute(null);
        Assert.False(vm.Paths.HasAbsolutePaths); // 別の場所なので直せない

        vm.Editor.SelectedStep!.Path = Path.Combine(dir, "bin", "a.exe");
        vm.Editor.Commit();
        Assert.True(vm.Paths.HasAbsolutePaths);
        Assert.Equal("1件を相対パスにする", vm.Paths.UseRelativeForAllLabel);
        vm.Paths.UseRelativeForAllCommand.Execute(null);
        Assert.False(vm.Paths.HasAbsolutePaths);
        Assert.Equal(@"bin\a.exe", vm.Editor.SelectedStep!.Path);
        Assert.Contains("1件", vm.Notice.Message);
        vm.Editor.UndoCommand.Execute(null);
        Assert.Equal(Path.Combine(dir, "bin", "a.exe"), vm.Editor.SelectedStep!.Path);
        Assert.True(vm.Paths.HasAbsolutePaths);
        return Task.CompletedTask;
    }));

    [Fact]
    public void 行ごとに相対パスと絶対パスを切り替え保存しても戻さない() => Ui.Run(() => InTempFolder(dir =>
    {
        var (exe, data) = (Path.Combine(dir, "bin", "a.exe"), Path.Combine(dir, "data"));
        var vm = Create(null, exe, @"D:\other\b.exe");
        vm.Editor.SelectAt(0);
        vm.Editor.SelectedStep!.WorkDir = data;
        Assert.False(vm.Paths.ToggleCommand.CanExecute(null)); // 基準になる場所がまだない
        Assert.Contains("場所を決める", vm.Paths.ToggleHint);

        var file = Path.Combine(dir, "job.toml");
        Assert.True(vm.File.SaveTo(file));
        var step = vm.Editor.SelectedStep;
        Assert.Equal((@"bin\a.exe", "data", "絶対パスにする"), (step.Path, step.WorkDir, vm.Paths.ToggleLabel));
        vm.Paths.ToggleCommand.Execute(null);
        Assert.Equal((exe, data, "相対パスにする"), (step.Path, step.WorkDir, vm.Paths.ToggleLabel));
        Assert.True(vm.File.SaveTo(file));
        Assert.Equal(exe, step.Path);
        vm.Paths.ToggleCommand.Execute(null);
        Assert.Equal((@"bin\a.exe", "data"), (step.Path, step.WorkDir));

        vm.Editor.SelectAt(1);
        Assert.False(vm.Paths.ToggleCommand.CanExecute(null)); // 別の場所なので直せない
        Assert.Contains("相対パスにできません", vm.Paths.ToggleHint);
        vm.Steps.AddRowCommand.Execute(null);
        Assert.False(vm.Paths.ToggleCommand.CanExecute(null));
        Assert.Contains("実行ファイルを指定する", vm.Paths.ToggleHint);
        return Task.CompletedTask;
    }));

    [Fact]
    public void 選んだ行だけをまとめて相対パスか絶対パスにする() => Ui.Run(() => InTempFolder(dir =>
    {
        string Full(string name) => Path.Combine(dir, name);
        var vm = Create(null, Full("a.exe"), Full("b.exe"), Full("c.exe"));
        Assert.True(vm.File.SaveTo(Full("job.toml")));
        string[] Paths() => [.. vm.Editor.Job.Steps.Select(s => s.Path)];

        Select(vm, 0, 2);
        Assert.False(vm.Paths.UseRelativeCommand.CanExecute(null));
        vm.Paths.UseAbsoluteCommand.Execute(null);
        Assert.Equal([Full("a.exe"), "b.exe", Full("c.exe")], Paths());
        Assert.False(vm.Paths.UseAbsoluteCommand.CanExecute(null));
        vm.Editor.UndoCommand.Execute(null); // まとめて1回で戻る
        Assert.Equal(["a.exe", "b.exe", "c.exe"], Paths());
        vm.Editor.RedoCommand.Execute(null);

        Select(vm, 0, 1);
        vm.Paths.UseRelativeCommand.Execute(null);
        Assert.Equal(["a.exe", "b.exe", Full("c.exe")], Paths());
        vm.Editor.CanEdit = false; // 実行中
        Assert.False(vm.Paths.UseAbsoluteCommand.CanExecute(null) || vm.Paths.ToggleCommand.CanExecute(null));
        return Task.CompletedTask;
    }));

    [Fact]
    public void 絶対パスにするときはネットワークドライブを共有の名前で書く()
    {
        var paths = new PathConverter(new FakeFiles());
        Assert.Equal(@"\\sv\share\bin\a.exe", paths.ExpandToShare(@"..\bin\a.exe", @"Z:\jobs"));
        Assert.Equal(@"%BIN%\a.exe", paths.ExpandToShare(@"%BIN%\a.exe", @"Z:\jobs"));
        Assert.Equal(@"bin\a.exe", paths.ExpandToShare(@"bin\a.exe", null));
    }

    [Fact]
    public void テストでは相対パスを設定ファイルの場所から探す() => Ui.Run(() => InTempFolder(async dir =>
    {
        var runner = new FakeRunner();
        var vm = Create(runner, Path.Combine(dir, "bin", "a.exe"));
        vm.Editor.SelectedStep!.TestArgs = "/t";
        _dialogs.File = Path.Combine(dir, "job.toml");
        vm.File.SaveCommand.Execute(null);
        Assert.Equal(@"bin\a.exe", vm.Editor.SelectedStep!.Path);
        await vm.Tests.TestAllCommand.ExecuteAsync(null);
        Assert.Contains($"CB_EXE={Path.Combine(dir, "bin", "a.exe")}", runner.Content);
        Assert.Contains(Path.Combine(dir, "bin", "a.exe"), _dialogs.Questions[^1]);
    }));

    // 新しく作る場所として dir だけがある状態
    private void OnlyFolder(string dir) => (_files.Exists, _files.Folders) = (File.Exists, f => f.TrimEnd('\\') == dir);

    [Fact]
    public void 場所を先に入力すると保存先になり保存するまでファイルは作らない() => Ui.Run(() => InTempFolder(async dir =>
    {
        Directory.CreateDirectory(Path.Combine(dir, "bin"));
        File.WriteAllText(Path.Combine(dir, "bin", "a.exe"), "");
        OnlyFolder(dir);
        var vm = Create(null, Path.Combine(dir, "bin", "a.exe"));
        var place = vm.File.SaveLocation;
        Assert.Equal(("", false), (place.Input, place.IsSettled));
        Assert.Equal("無題 - CmdBuilder", vm.File.Title);

        place.Input = $"\"{Path.Combine(dir, "サンプル")}\""; // 拡張子は省ける
        Assert.Contains("サンプル.toml と サンプル.cmd", place.Hint);
        Assert.True(await vm.File.ApplyLocation());
        Assert.Equal((Path.Combine(dir, "サンプル.toml"), true), (place.Input, place.IsSettled)); // 欄は残り、決まった場所を示す
        Assert.True(vm.File.IsPlanned);
        Assert.Equal(@"bin\a.exe", vm.Editor.SelectedStep!.Path); // 場所が決まれば相対パスになる
        Assert.False(File.Exists(Path.Combine(dir, "サンプル.toml")));

        place.Input = Path.Combine(dir, "別サンプル.cmd"); // 名前を間違えたので直す
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null); // Enterを押さずに更新しても、入力した場所にできる
        Assert.True(File.Exists(Path.Combine(dir, "別サンプル.toml")));
        Assert.Contains(Path.Combine(dir, "別サンプル.cmd"), _files.Written.Keys);
        Assert.False(File.Exists(Path.Combine(dir, "サンプル.toml")));
        Assert.False(vm.File.IsPlanned);
        Assert.Null(_dialogs.FileName); // 保存先は尋ねない
    }));

    [Fact]
    public void 今あるファイルの場所を入力すると確かめてから開く() => Ui.Run(() => InTempFolder(async dir =>
    {
        var toml = Path.Combine(dir, "job.toml");
        Assert.True(Create(null, @"D:\old.exe").File.SaveTo(toml));
        OnlyFolder(dir);
        var vm = Create(null, @"D:\new.exe");
        vm.File.SaveLocation.Input = Path.Combine(dir, "job");
        _dialogs.SaveAnswer = null; // 取り消す
        vm.File.SaveCommand.Execute(null);
        await Until(() => vm.File.SaveLocation.Input == "");
        Assert.Equal("new", Names(vm));

        vm.File.SaveLocation.Input = Path.Combine(dir, "job");
        _dialogs.SaveAnswer = false;
        Assert.False(await vm.File.ApplyLocation());
        Assert.Equal("old", Names(vm));
        Assert.Contains("job.toml", vm.File.Title);
        Assert.Equal(toml, vm.File.SaveLocation.Input);

        vm.File.NewCommand.Execute(null);
        Assert.Equal("", vm.File.SaveLocation.Input);
    }));

    [Theory]
    [InlineData("サンプル.toml", "で始まる場所")]
    [InlineData(@"D:\jobs\", "ファイル名を入力")]
    [InlineData(@"D:\jobs", "ファイル名を入力")]
    [InlineData(@"D:\none\サンプル.toml", @"フォルダーがありません: D:\none")]
    [InlineData(@"D:\jobs\サン?プル.toml", "使えない文字")]
    public void 使えない場所は欄の下で知らせて保存しない(string input, string expected) => Ui.Run(async () =>
    {
        OnlyFolder(@"D:\jobs");
        var vm = Create(null);
        vm.File.SaveLocation.Input = input;
        Assert.False(await vm.File.ApplyLocation());
        Assert.Contains(expected, vm.File.SaveLocation.Hint);
        Assert.True(vm.File.SaveLocation.HasError);
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Empty(_files.Written);
        vm.File.SaveLocation.Input += "x";
        Assert.False(vm.File.SaveLocation.HasError); // 直し始めたら消す
        vm.File.CancelLocationCommand.Execute(null);
        Assert.Equal("", vm.File.SaveLocation.Input);
    });

    [Fact]
    public void フォルダーを落とすと名前の入力を待つ() => Ui.Run(() => InTempFolder(async dir =>
    {
        OnlyFolder(dir);
        var vm = Create(null);
        var focused = 0;
        vm.File.SaveLocation.FocusRequested += (_, _) => focused++;
        vm.DropFiles([dir], 0);
        Assert.Equal((dir + "\\", 1), (vm.File.SaveLocation.Input, focused));
        Assert.Empty(_dialogs.Errors);

        vm.File.SaveLocation.Input += "job";
        await vm.File.ApplyLocation();
        File.WriteAllText(Path.Combine(dir, "job.toml"), "別の人が作った");
        _dialogs.Answer = false;
        vm.File.SaveCommand.Execute(null); // 決めたあとにできたファイルは、黙って上書きしない
        Assert.Contains("上書きしますか", Assert.Single(_dialogs.Questions));
        Assert.Equal("別の人が作った", File.ReadAllText(Path.Combine(dir, "job.toml")));

        _dialogs.Answer = true;
        vm.File.SaveCommand.Execute(null);
        Assert.False(vm.File.IsPlanned);
        vm.DropFiles([dir], 0); // 保存したあとは、次のジョブの名前を待つ
        Assert.Equal((dir + "\\", 2), (vm.File.SaveLocation.Input, focused));
    }));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void 保存済みのジョブで新しい場所を入力するとコピーか空かを尋ねる(bool? copy) => Ui.Run(() => InTempFolder(async dir =>
    {
        OnlyFolder(dir);
        var (first, second) = (Path.Combine(dir, "サンプル.toml"), Path.Combine(dir, "別サンプル.toml"));
        var vm = Create(null, @"D:\a.exe");
        Assert.True(vm.File.SaveTo(first));
        var saved = File.ReadAllText(first);

        var place = vm.File.SaveLocation;
        place.Input = first.ToUpperInvariant(); // 同じ場所なら、何も尋ねない
        Assert.True(await vm.File.ApplyLocation());
        place.Input = ""; // 消しただけなら元に戻す
        Assert.True(await vm.File.ApplyLocation());
        Assert.Equal(first, place.Input);
        Assert.Empty(_dialogs.Questions);

        _dialogs.CopyAnswer = copy;
        place.Input = second;
        Assert.Equal(copy == true, await vm.File.ApplyLocation());
        Assert.Equal("copy", Assert.Single(_dialogs.Questions));
        Assert.Equal(copy == null ? first : second, place.Input);
        Assert.Equal(copy == false ? "" : "a", Names(vm));
        Assert.Equal(copy != null, vm.File.IsPlanned);
        Assert.Equal(copy == true, vm.File.Title.StartsWith('●')); // コピーは、まだ保存していない
        Assert.False(File.Exists(second));
        Assert.Equal(saved, File.ReadAllText(first)); // 元のファイルは変えない
    }));

    [Fact]
    public void 行を足してから実行ファイルを指定すると名前も入る() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\c.exe");
        vm.Editor.Select([vm.Editor.Job.Steps[0]]);
        var requested = 0;
        vm.Steps.PathRequested += (_, _) => requested++;
        vm.Steps.AddRowCommand.Execute(null);
        var step = vm.Editor.SelectedStep!;
        Assert.Equal((1, 1), (requested, vm.Editor.Job.Steps.IndexOf(step))); // 選んでいた行の次に入る
        Assert.Equal(("", "(名前なし)"), (step.Path, step.ListName));

        step.Path = "\"D:\\処理A.exe\"";
        Assert.Equal(("", @"D:\処理A.exe"), (step.Name, step.Path)); // 入力の途中では入れない
        step.FillName();
        Assert.Equal("処理A", step.Name);
        step.Path = ""; // 名前が同じでも、一緒には消さない
        step.FillName();
        Assert.Equal("処理A", step.Name);
        step.Name = "";
        _files.Unc = path => path.StartsWith("Z:") ? @"\\sv\share" + path[2..] : null;
        vm.Steps.SetExe(@"Z:\処理B.exe"); // 参照やドロップでも、ネットワークドライブなら変換する
        Assert.Equal(("処理B", @"\\sv\share\処理B.exe"), (step.Name, step.Path));

        vm.Steps.SetExe(@"D:\b.exe"); // すでにある名前は変えない
        Assert.Equal(("処理B", @"D:\b.exe"), (step.Name, step.Path));
        return Task.CompletedTask;
    });

    [Fact]
    public void 一覧の番号はcmdと同じで並べ替えや種類の変更にもついてくる() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        string Numbers() => string.Concat(vm.Editor.Job.Steps.Select(s => s.Name + s.Number));
        Assert.Equal("a[1]b[2]c[3]", Numbers());

        vm.Editor.Job.Steps[1].Enabled = false; // 無効の行も数える
        vm.Steps.MoveUpCommand.Execute(null);
        Assert.Equal("a[1]c[2]b[3]", Numbers());
        vm.Editor.Job.Steps[0].Path = ""; // コメント行は数えない
        Assert.Equal("ac[1]b[2]", Numbers());
        vm.Editor.Commit();
        Assert.Contains("rem [1] c\r\n", vm.Review.Preview);
        Assert.Contains("rem [2] b (無効", vm.Review.Preview);

        vm.Editor.SelectAt(0);
        vm.Steps.DeleteCommand.Execute(null);
        Assert.Equal("c[1]b[2]", Numbers());
        return Task.CompletedTask;
    });

    [Fact]
    public void 番号や結果が変わっただけでは未保存にしない() => Ui.Run(() => InTempFolder(dir =>
    {
        var vm = Create(null, @"D:\a.exe");
        vm.Editor.Commit();
        Assert.True(vm.File.IsDirty);
        Assert.True(vm.File.SaveTo(Path.Combine(dir, "job.toml")));
        Assert.False(vm.File.IsDirty);

        vm.Editor.SelectedStep!.Status = "実行中";
        vm.Editor.Commit();
        Assert.False(vm.File.IsDirty);
        vm.Editor.SelectedStep.Args = "/x";
        vm.Editor.Commit();
        Assert.True(vm.File.IsDirty);
        return Task.CompletedTask;
    }));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 足したばかりの行は入力するか離れるまでエラーを見せない(bool leave) => Ui.Run(async () =>
    {
        var vm = Create(null, Environment.ProcessPath!);
        vm.Steps.AddRowCommand.Execute(null);
        var step = vm.Editor.SelectedStep!;
        vm.Editor.Commit();
        await Task.Delay(400);
        Assert.False(step.Issues.HasError);
        Assert.False(vm.Review.HasIssues);

        if (leave) vm.Editor.SelectAt(0);
        else (step.Args, step.Args) = ("/x", "");
        await Until(() => step.Issues.HasError);
        Assert.True(vm.Review.HasIssues);
    });

    [Fact]
    public void 足したばかりの行があればcmdは更新しない() => Ui.Run(async () =>
    {
        var vm = Create();
        vm.Steps.AddRowCommand.Execute(null);
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Contains("名前か実行ファイルを入力してください", Assert.Single(_dialogs.Errors));
        Assert.Empty(_files.Written);
    });

    [Fact]
    public void 進み具合に一覧と同じ番号を出す() => Ui.Run(() =>
    {
        var progress = new TestProgressViewModel();
        progress.Start(1);
        Assert.StartsWith("(1/1件・", progress.Text);
        progress.Apply(new StepViewModel { Name = "b", Number = "[2]" }, new TestStarted(1));
        Assert.StartsWith("[2] b (1/1件・", progress.Text);
        progress.Finish([]);
        return Task.CompletedTask;
    });

    [Fact]
    public void 実行ファイルを空にすると名前だけの行はコメントになり指定すれば戻る() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe");
        var step = vm.Editor.SelectedStep!;
        List<string?> changed = [];
        step.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        step.Name = "前半の処理";
        step.Enabled = false;
        step.Path = "";
        Assert.Equal((true, false), (step.IsComment, step.IsOff)); // コメントに無効はない
        Assert.Contains(nameof(step.IsComment), changed);
        Assert.False(vm.Steps.ToggleEnabledCommand.CanExecute(null));

        vm.Steps.SetExe(@"D:\b.exe");
        Assert.Equal((true, "前半の処理"), (step.IsExe, step.Name));
        return Task.CompletedTask;
    });

    [Fact]
    public void 名前のない行を開いても書き換えない()
        => Assert.Equal("", StepViewModel.From(new Step { Path = @"D:\a.exe" }).Name);

    [Fact]
    public void 既定では失敗しても次へ進み中断は行ごとに選ぶ() => Ui.Run(async () =>
    {
        var vm = Create(null, @"D:\a.exe");
        Assert.False(vm.Editor.SelectedStep!.StopOnError);
        await Until(() => vm.Review.Preview.Contains("|| call :失敗しても続行"));
        vm.Editor.SelectedStep.StopOnError = true;
        await Until(() => vm.Review.Preview.Contains("|| goto :中断"));
        vm.Editor.UndoCommand.Execute(null);
        Assert.False(vm.Editor.SelectedStep!.StopOnError);
    });

    [Fact]
    public void 控えから戻したジョブの場所を入力欄に示す() => Ui.Run(() =>
    {
        _drafts.Abandoned.Add(new("1", new("version = 1", @"D:\job.toml"), DateTime.Now));
        var vm = Create(null);
        vm.Drafts.OfferRestore();
        Assert.Equal(@"D:\job.toml", vm.File.SaveLocation.Input);
        return Task.CompletedTask;
    });
    [Fact]
    public void ログの出力先は初期値から変えたときだけ見せる() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe");
        Assert.False(vm.LogFolder.HasNote);
        vm.LogFolder.ChangeCommand.Execute(null); // 取り消した
        Assert.Equal("logs", vm.Editor.Job.LogDir);

        _dialogs.LogDirAnswer = @"E:\logs";
        vm.LogFolder.ChangeCommand.Execute(null);
        Assert.Equal(@"E:\logs", vm.Editor.Job.LogDir);
        Assert.Equal(@"ログ: E:\logs", vm.LogFolder.Note);
        Assert.Contains(@"E:\logs", vm.Review.Preview);

        vm.Editor.UndoCommand.Execute(null);
        Assert.Equal("logs", vm.Editor.Job.LogDir);
        Assert.False(vm.LogFolder.HasNote);

        vm.Editor.CanEdit = false; // テスト実行中
        Assert.False(vm.LogFolder.ChangeCommand.CanExecute(null));
        return Task.CompletedTask;
    });

    [Fact]
    public void ログのフォルダーは設定ファイルの場所から探す() => Ui.Run(() => InTempFolder(async dir =>
    {
        var vm = Create(null, @"D:\a.exe");
        await vm.LogFolder.OpenCommand.ExecuteAsync(null);
        Assert.Single(_dialogs.Errors);

        _dialogs.File = Path.Combine(dir, "job.toml");
        vm.File.SaveCommand.Execute(null);
        await vm.LogFolder.OpenCommand.ExecuteAsync(null);
        vm.Editor.Job.LogDir = @"E:\logs";
        await vm.LogFolder.OpenCommand.ExecuteAsync(null);
        Assert.Equal([Path.Combine(dir, "logs"), @"E:\logs"], _folders.Opened);
    }));

    [Fact]
    public void 最近使ったファイルを新しい順に覚え開けなければ外せる() => Ui.Run(() =>
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var vm = Create(null, @"D:\a.exe");
            string[] files = [Path.Combine(dir, "1.toml"), Path.Combine(dir, "2.toml")];
            foreach (var f in files)
            {
                _dialogs.File = f;
                vm.File.SaveAsCommand.Execute(null);
            }
            Assert.Equal([files[1], files[0]], _settings.Settings.RecentFiles);
            vm.File.OpenRecentCommand.Execute(files[0].ToUpperInvariant());
            Assert.Equal(2, vm.Recent.Files.Count); // 大文字小文字の違いは同じファイル

            File.Delete(files[1]);
            vm.File.OpenRecentCommand.Execute(files[1]);
            Assert.Single(_dialogs.Errors);
            Assert.Single(_settings.Settings.RecentFiles);
        }
        finally { Directory.Delete(dir, true); }
        return Task.CompletedTask;
    });

    [Fact]
    public void 更新の前に変わる行を見せ前の版の控えを残す() => Ui.Run(async () =>
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var vm = Create(null, @"D:\a.exe");
            _dialogs.File = Path.Combine(dir, "job.toml");
            var cmd = Path.Combine(dir, "job.cmd");
            await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
            Assert.Empty(_dialogs.Questions); // 新しく作るだけなら尋ねない
            var first = _files.Written[cmd];

            await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
            Assert.Empty(_dialogs.Questions); // 変わらなければ尋ねず、控えも作らない
            Assert.DoesNotContain(cmd + ".bak", _files.Written.Keys);

            vm.Editor.SelectedStep!.Args = "/new";
            _dialogs.Answer = false;
            await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
            Assert.Equal(first, _files.Written[cmd]);
            Assert.Contains(_dialogs.Changes, c => c.Kind == DiffKind.Added && c.Text.Contains("/new"));

            _dialogs.Answer = true;
            await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
            Assert.Contains("/new", _files.Written[cmd]);
            Assert.Equal(first, _files.Written[cmd + ".bak"]);
            Assert.Contains("job.cmd.bak", vm.Notice.Message);

            _files.Written[cmd] = "echo 手書き";
            await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
            Assert.Equal("echo 手書き", _files.Written[cmd + ".original.bak"]);
        }
        finally { Directory.Delete(dir, true); }
    });

    [Fact]
    public void 実行中のcmdは更新せず設定ファイルも保存しない() => Ui.Run(() => InTempFolder(async dir =>
    {
        var vm = Create(null, @"D:\a.exe");
        _dialogs.File = Path.Combine(dir, "job.toml");
        _files.InUse = true;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Contains("実行中", Assert.Single(_dialogs.Errors));
        Assert.Empty(_files.Written);
        Assert.False(File.Exists(_dialogs.File));

        _files.InUse = false;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Contains(Path.Combine(dir, "job.cmd"), _files.Written.Keys);
    }));

    [Theory]
    [InlineData(@"D:\job\v1.2", "v1.2.toml と v1.2.cmd")]
    [InlineData(@"D:\job\v1.2.toml", "v1.2.toml と v1.2.cmd")]
    [InlineData(@"D:\job\a.cmd", "a.toml と a.cmd")]
    public async Task 場所の説明には実際にできる名前を出す(string input, string expected)
    {
        _files.Exists = _ => false;
        _files.Folders = path => path == @"D:\job";
        var place = new SaveLocationViewModel(_files) { Input = input };
        Assert.Contains(expected, place.Hint);
        Assert.StartsWith(Path.GetFileName((await place.ReadAsync())!.File), expected);
    }

    [Fact]
    public void 見つからないパスはcmdが変わるときだけ変わる行と一緒に見せる() => Ui.Run(() => InTempFolder(async dir =>
    {
        _files.Exists = _ => false;
        var vm = Create(null, @"D:\a.exe");
        _dialogs.File = Path.Combine(dir, "job.toml");
        _dialogs.Answer = false;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Contains("見つかりません", Assert.Single(_dialogs.Questions));
        Assert.False(_dialogs.Careful); // 別のサーバー用のcmdでは、いつも出る
        Assert.Empty(_files.Written);
        Assert.False(File.Exists(_dialogs.File)); // 断ったら設定ファイルも保存しない

        _dialogs.Answer = true;
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Equal(2, _dialogs.Questions.Count); // 変わらなければ尋ねない

        vm.Editor.SelectedStep!.Args = "/new";
        await vm.Output.UpdateCmdCommand.ExecuteAsync(null);
        Assert.Equal(3, _dialogs.Questions.Count);
        Assert.Contains("見つかりません", _dialogs.Questions[2]);
        Assert.Contains(_dialogs.Changes, c => c.Text.Contains("/new"));
    }));

    [Fact]
    public void 選んだ行の失敗したら中断をまとめて変え1回で元に戻せる() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        vm.Editor.Job.Steps.Add(new StepViewModel { Name = "見出し" });
        string Stops() => string.Concat(vm.Editor.Job.Steps.Select(s => s.StopOnError ? "o" : "x"));
        Select(vm, 0, 1);
        Assert.False(vm.Steps.ContinueOnErrorCommand.CanExecute(null));
        vm.Steps.StopOnErrorCommand.Execute(null);
        Assert.Equal("ooxx", Stops());
        vm.Editor.Commit();

        Select(vm, 0, 1, 2, 3); // 混ざっていれば、どちらにもそろえられる
        Assert.True(vm.Steps.StopOnErrorCommand.CanExecute(null));
        vm.Steps.ContinueOnErrorCommand.Execute(null);
        Assert.Equal("xxxx", Stops());
        vm.Editor.UndoCommand.Execute(null);
        Assert.Equal("ooxx", Stops());

        Select(vm, 3); // コメント行には関係ない
        Assert.False(vm.Steps.StopOnErrorCommand.CanExecute(null));
        return Task.CompletedTask;
    });

    [Fact]
    public void 選んだ行の有効と無効をまとめて切り替える() => Ui.Run(() =>
    {
        var vm = Create(null, @"D:\a.exe", @"D:\b.exe", @"D:\c.exe");
        string Enabled() => string.Concat(vm.Editor.Job.Steps.Select(s => s.Enabled ? "o" : "x"));
        Select(vm, 0, 2);
        vm.Steps.ToggleEnabledCommand.Execute(null);
        Assert.Equal("xox", Enabled());
        Select(vm, 0, 1);
        vm.Steps.ToggleEnabledCommand.Execute(null);
        Assert.Equal("oox", Enabled());

        return Task.CompletedTask;
    });

    [Fact]
    public void 編集中の内容を控え保存するか捨てると消す() => Ui.Run(() =>
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".toml");
        try
        {
            var vm = Create();
            Assert.Null(_drafts.Current);
            AddComment(vm);
            vm.Editor.Commit();
            Assert.Contains("コメント", _drafts.Current!.Text);

            _dialogs.File = file;
            vm.File.SaveCommand.Execute(null);
            Assert.Null(_drafts.Current);

            AddComment(vm);
            Assert.False(vm.ConfirmClose()); // 閉じるのをやめた
            Assert.Equal(file, _drafts.Current!.File);
            _dialogs.SaveAnswer = false;
            Assert.True(vm.ConfirmClose());
            Assert.Null(_drafts.Current);
        }
        finally { File.Delete(file); }
        return Task.CompletedTask;
    });

    [Fact]
    public void 残っていた控えを復元すると未保存として続けられる() => Ui.Run(() =>
    {
        var old = Create(null, @"D:\a.exe");
        old.Editor.Commit();
        _drafts.Abandoned.Add(new("1", _drafts.Current! with { File = @"D:\job.toml" }, DateTime.Now));

        var vm = Create();
        _dialogs.RestoreAnswer = null;
        vm.Drafts.OfferRestore();
        Assert.Single(_drafts.Abandoned); // あとで決める

        _dialogs.RestoreAnswer = true;
        vm.Drafts.OfferRestore();
        Assert.Equal("a", Names(vm));
        Assert.Equal("● job.toml - CmdBuilder", vm.File.Title);
        Assert.Contains("job.toml", vm.File.Title);
        Assert.Empty(_drafts.Abandoned);
        Assert.NotNull(_drafts.Current); // 復元した内容も控える
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(@"\\sv\share\a.exe", @"\\sv\share", @"\a.exe")]
    [InlineData("a.exe", "", "a.exe")]
    [InlineData("", "", "")]
    public void 一覧に出すパスをフォルダーとexeの名前に分ける(string path, string folder, string file)
    {
        var step = new StepViewModel { Path = path };
        Assert.Equal((folder, file), (step.PathFolder, step.PathFile));
    }
}
