using System.Windows;
using System.Windows.Threading;

using CmdBuilder.Application;

namespace CmdBuilder.Presentation.Services;

/// <summary>
/// 色の切り替えが重なって起きるエラーを受け止め、落ち着いてから色を合わせ直す。
/// WPFは、Windowsの色が変わるたびに画面全体のスタイルを作り直す。壁紙に合わせて色が変わるときのように知らせが続くと、
/// 作り直している途中で次の作り直しが始まり、「循環参照」のエラーになる。先に始めたほうは最後まで進むので、画面は壊れない。
/// </summary>
public sealed class ThemeGuard(IErrorLog log)
{
    private bool _waiting;

    public void Attach(Dispatcher dispatcher)
        => dispatcher.UnhandledException += (_, e) =>
        {
            if (!IsOverlap(e.Exception)) return;
            e.Handled = true;
            if (_waiting) return;
            _waiting = true;
            log.Write(e.Exception);
            dispatcher.BeginInvoke(Reapply, DispatcherPriority.ApplicationIdle);
        };

    /// <summary>Windowsの色に合わせている途中のエラーか。</summary>
    public static bool IsOverlap(Exception error)
        => error is InvalidOperationException && error.StackTrace?.Contains("System.Windows.ThemeManager.OnSystemThemeChanged") == true;

    private void Reapply()
    {
        _waiting = false;
#pragma warning disable WPF0001 // ThemeMode は評価用の機能
        if (System.Windows.Application.Current is not { } app || app.ThemeMode != ThemeMode.System) return;
        // 同じ値を入れ直しても何も起きないので、いったん別の値にする。続けて戻すので、途中の色は見えない
        app.ThemeMode = ThemeMode.Light;
        app.ThemeMode = ThemeMode.System;
#pragma warning restore WPF0001
    }
}
