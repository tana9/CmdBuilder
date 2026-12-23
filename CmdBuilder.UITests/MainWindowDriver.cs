using System.Diagnostics;
using System.Runtime.InteropServices;

using CmdBuilder.Infrastructure;

using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace CmdBuilder.UITests;

/// <summary>起動したアプリのメイン画面を、使う人と同じ名前の部品で動かす。</summary>
internal sealed partial class MainWindowDriver : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly UIA3Automation _automation = new();
    private readonly FlaUI.Core.Application _app;
    private readonly Window _window;

    /// <param name="userFolder">設定や控えの置き場所。手元のものに触れないようにする。</param>
    public MainWindowDriver(string userFolder)
    {
        var info = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "CmdBuilder.exe")) { UseShellExecute = false };
        info.Environment[UserFolder.OverrideVariable] = userFolder;
        _app = FlaUI.Core.Application.Launch(info);
        _window = _app.GetMainWindow(_automation, Timeout) ?? throw new InvalidOperationException("画面が出ません");
        WaitFor(() => _window.Title.StartsWith("サンプル", StringComparison.Ordinal), "デバッグ版のサンプルが開く");
    }

    public string Title => _window.Title;

    public IEnumerable<string> Rows => Find("ステップの一覧", ControlType.List).AsListBox().Items.Select(i => i.Name);

    /// <summary>「問題」タブの説明。タブが出ていなければ null。</summary>
    public string? IssueTab => _window.FindAllDescendants(c => c.ByControlType(ControlType.TabItem))
        .FirstOrDefault(t => t.Name.StartsWith("問題", StringComparison.Ordinal) && !t.IsOffscreen)?.Name;

    public void Click(string button) => Find(button, ControlType.Button).AsButton().Invoke();

    /// <summary>「…」メニューの項目を選ぶ。</summary>
    public void ChooseFromMenu(string item)
    {
        Click("その他");
        // メニューは、メイン画面とは別の窓に出る
        var found = Retry.WhileNull(() => _automation.GetDesktop().FindFirstDescendant(c =>
            c.ByProcessId(_app.ProcessId).And(c.ByControlType(ControlType.MenuItem)).And(c.ByName(item))), Timeout).Result;
        (found ?? throw new InvalidOperationException($"メニューに「{item}」がありません")).AsMenuItem().Invoke();
    }

    /// <summary>設定ファイルの場所を入力して、Enterで決める。</summary>
    public void EnterLocation(string file)
    {
        var box = Find("設定ファイルの場所", ControlType.Edit).AsTextBox();
        box.Text = file;
        _window.SetForeground();
        box.Focus();
        WaitFor(() => box.Properties.HasKeyboardFocus, "場所の欄に入力位置が移る");
        // キーボードから送ると、PCを使っている最中にほかのアプリへ届くことがあるので、この窓に直接送る
        PostMessage(_window.Properties.NativeWindowHandle.Value, KeyDown, Enter, 0);
    }

    public void SelectRow(string name)
        => Find("ステップの一覧", ControlType.List).AsListBox().Items.Single(i => i.Name == name).Select();

    public string Read(string field) => Find(field, ControlType.Edit).AsTextBox().Text;

    public void Write(string field, string text) => Find(field, ControlType.Edit).AsTextBox().Text = text;

    /// <summary>画面に反映されるまで待つ。</summary>
    public static void WaitFor(Func<bool> condition, string what)
        => Assert.That(Retry.WhileFalse(condition, Timeout, ignoreException: true).Success, Is.True, $"{what}のを待ちましたが、そうなりません");

    public void SaveScreenshot(string file)
    {
        using var image = Capture.Element(_window);
        image.ToFile(file);
    }

    private const uint KeyDown = 0x0100; // WM_KEYDOWN
    private const nint Enter = 0x0D; // VK_RETURN

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    private AutomationElement Find(string name, ControlType type)
        => Retry.WhileNull(() => _window.FindFirstDescendant(c => c.ByControlType(type).And(c.ByName(name))), Timeout).Result
            ?? throw new InvalidOperationException($"「{name}」が見つかりません");

    /// <summary>保存の確認を出さずに終わらせる。控えは一時フォルダーごと消える。</summary>
    public void Dispose()
    {
        _app.Kill();
        _app.Dispose();
        _automation.Dispose();
    }
}
