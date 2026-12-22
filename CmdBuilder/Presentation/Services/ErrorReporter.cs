using System.Windows.Threading;

using CmdBuilder.Application;

namespace CmdBuilder.Presentation.Services;

/// <summary>想定外のエラーを記録して知らせ、編集を続けられるようにする。</summary>
public sealed class ErrorReporter(IErrorLog log, IDialogService dialogs)
{
    private const int GiveUpCount = 3;
    private static readonly TimeSpan Period = TimeSpan.FromSeconds(30);

    private readonly Queue<DateTime> _recent = new();
    private bool _showing;

    /// <summary>画面の処理で起きたエラーを受け取る。</summary>
    /// <param name="stop">続けられないときに呼ぶ。</param>
    public void Attach(Dispatcher dispatcher, Action stop)
    {
        dispatcher.UnhandledException += (_, e) =>
        {
            if (e.Handled) return; // ほかで受け止めたもの
            e.Handled = true;
            if (!Report(e.Exception)) stop();
        };
        // 裏の処理のエラーは止められないので、記録だけ残す
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) log.Write(ex); };
    }

    /// <returns>続けてよければ true。短い間に繰り返すなら、直らないとみて false。</returns>
    public bool Report(Exception error)
    {
        var file = log.Write(error);
        if (_showing) return true; // 知らせている間に重ねて出さない

        var now = DateTime.UtcNow;
        while (_recent.TryPeek(out var old) && now - old > Period) _recent.Dequeue();
        _recent.Enqueue(now);
        var goOn = _recent.Count < GiveUpCount;

        _showing = true;
        try
        {
            dialogs.ShowError((goOn
                    ? "想定外のエラーが起きました。編集は続けられますが、早めに保存してください。"
                    : "想定外のエラーが続いたため、終了します。保存していない内容は、次に起動したときに復元できます。")
                + $"\n\n{error.Message}" + (file == null ? "" : $"\n\n詳しい内容: {file}"));
        }
        finally { _showing = false; }
        return goOn;
    }
}
