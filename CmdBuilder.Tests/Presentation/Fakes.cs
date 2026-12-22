using CmdBuilder.Application;
using CmdBuilder.Domain;
using CmdBuilder.Presentation.Services;

namespace CmdBuilder.Tests.Presentation;

internal sealed class FakeDialogs : IDialogService
{
    public List<string> Errors { get; } = [];
    public List<string> Infos { get; } = [];
    public List<string> Questions { get; } = [];
    public bool Answer { get; set; } = true;
    public bool? SaveAnswer { get; set; }
    public CmdUse? CmdAnswer { get; set; }
    public string? OfferedJob { get; private set; }
    public string? File { get; set; }
    public string? Directory { get; private set; }
    public string? FileName { get; private set; }

    public bool IsOpen { get; set; }
    public void ShowInfo(string message) => Infos.Add(message);
    public void ShowError(string message) => Errors.Add(message);
    public bool Ask(string message, string yes, string no) { Questions.Add(message); return Answer; }
    public bool? AskSave() { Questions.Add("save"); return SaveAnswer; }
    public bool? CopyAnswer { get; set; }
    public bool? AskCopy(string file) { Questions.Add("copy"); return CopyAnswer; }
    public CmdUse? AskCmdUse(string cmd, string? job) { Questions.Add("cmd"); OfferedJob = job; return CmdAnswer; }
    public IReadOnlyList<DiffLine> Changes { get; private set; } = [];
    public bool? RestoreAnswer { get; set; } = true;

    public bool Careful { get; private set; }

    public bool ConfirmUpdate(string message, IReadOnlyList<string> warnings, IReadOnlyList<DiffLine> changes, bool careful)
    {
        Questions.Add(string.Join("\n", [message, .. warnings]));
        (Changes, Careful) = (changes, careful);
        return Answer;
    }

    public bool? AskRestore(string message) { Questions.Add(message); return RestoreAnswer; }
    public string? LogDirAnswer { get; set; }
    public string? AskLogDir(string current, string? cmdFolder) => LogDirAnswer;
    public string? OpenJob() => File;
    public string? SaveJob(string fileName, string directory) { (FileName, Directory) = (fileName, directory); return File; }
    public string? ChooseJobLocation(string fileName, string directory) => File;
    public string? OpenExe() => File;
}

internal sealed class FakeClipboard : IClipboardService
{
    public IReadOnlyList<string> Files { get; set; } = [];
    public string Text { get; set; } = "";

    public IReadOnlyList<string> GetFiles() => Files;
    public string GetText() => Text;
    public void SetText(string text) => Text = text;
}

internal sealed class FakeFiles : IFileSystem, ICmdFileStore
{
    public Dictionary<string, string> Written { get; } = [];

    public Func<string, bool> Exists { get; set; } = _ => true;

    public bool FileExists(string path) => Exists(path);
    public Func<string, bool> Folders { get; set; } = _ => true;
    public bool DirectoryExists(string path) => Folders(path);
    public Func<string, string?> Unc { get; set; } = path => path.StartsWith("Z:") ? @"\\sv\share" + path[2..] : null;
    public string? ToUnc(string path) => Unc(path);
    public string? Read(string file) => Written.GetValueOrDefault(file);
    public bool InUse { get; set; }
    public bool IsInUse(string file) => InUse;
    public void Write(string file, string content) => Written[file] = content;

    public string Backup(string file, bool keepForever)
    {
        var name = file + (keepForever ? ".original.bak" : ".bak");
        Written[name] = Written[file];
        return name;
    }
}

internal sealed class FakeRunner(params string[] lines) : ITestRunner
{
    public string? Content { get; private set; }

    // 実物と同じく、出力は別スレッドから届く
    public Task<int> RunAsync(string content, Action<string> onLine) => Task.Run(() =>
    {
        Content = content;
        foreach (var line in lines) onLine(line);
        return 0;
    });

    public void Cancel() { }
}

internal sealed class FakeSettings : ISettingsStore
{
    public UserSettings Settings { get; set; } = new();

    public UserSettings Load() => Settings;
    public void Save(UserSettings settings) => Settings = settings;
}

internal sealed class FakeFolders : IFolderOpener
{
    public List<string> Opened { get; } = [];

    public List<string> Selected { get; } = [];

    public void Open(string directory) => Opened.Add(directory);
    public void Select(string file) => Selected.Add(file);
}

internal sealed class FakeDrafts : IDraftStore
{
    public Draft? Current { get; private set; }
    public List<AbandonedDraft> Abandoned { get; } = [];

    public void Save(Draft draft) => Current = draft;
    public void Clear() => Current = null;
    public IReadOnlyList<AbandonedDraft> FindAbandoned() => [.. Abandoned];
    public void Discard(string id) => Abandoned.RemoveAll(d => d.Id == id);
}

internal sealed class FakeErrorLog : IErrorLog
{
    public List<Exception> Errors { get; } = [];

    public string? Write(Exception error) { Errors.Add(error); return null; }
}
