using System.ComponentModel;
using System.Windows;

using CmdBuilder.Presentation.ViewModels;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Views;

/// <summary>ウィンドウの位置と大きさを、前に閉じたときに戻す。</summary>
public sealed class WindowPlacementBehavior : Behavior<Window>
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(WindowPlacementViewModel), typeof(WindowPlacementBehavior),
        new PropertyMetadata(null, (d, _) => ((WindowPlacementBehavior)d).Restore()));

    public WindowPlacementViewModel? Source { get => (WindowPlacementViewModel?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }

    protected override void OnAttached() => AssociatedObject.SourceInitialized += OnSourceInitialized;

    protected override void OnDetaching()
    {
        AssociatedObject.SourceInitialized -= OnSourceInitialized;
        AssociatedObject.Closing -= OnClosing;
    }

    // 閉じてよいかを確かめる処理より後に呼ばれるよう、遅れて登録する
    private void OnSourceInitialized(object? sender, EventArgs e) => AssociatedObject.Closing += OnClosing;

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!e.Cancel && AssociatedObject.RestoreBounds is { IsEmpty: false } r)
            Source?.Save(r.Left, r.Top, r.Width, r.Height, AssociatedObject.WindowState == WindowState.Maximized);
    }

    private void Restore()
    {
        if (AssociatedObject is not { } window || Source?.Load() is not { } p) return;
        (window.Width, window.Height) = (Math.Max(p.Width, window.MinWidth), Math.Max(p.Height, window.MinHeight));
        // 外したモニターの位置に出すと操作できないので、つかめる分が見えるときだけ戻す
        var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var visible = Rect.Intersect(screen, new Rect(p.Left, p.Top, window.Width, 40));
        if (visible is { IsEmpty: false, Width: >= 120, Height: >= 30 })
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            (window.Left, window.Top) = (p.Left, p.Top);
        }
        if (p.Maximized) window.WindowState = WindowState.Maximized;
    }
}
