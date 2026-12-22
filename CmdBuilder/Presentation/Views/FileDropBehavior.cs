using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

using CmdBuilder.Presentation.ViewModels;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Views;

/// <summary>エクスプローラーから落としたファイルを、コマンドに渡す。受け取れるかもコマンドに尋ねる。</summary>
public sealed class FileDropBehavior : Behavior<UIElement>
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
        nameof(Command), typeof(ICommand), typeof(FileDropBehavior));

    /// <summary>この部品の上に落としたときの、場所の種類。</summary>
    public static readonly DependencyProperty AreaProperty = DependencyProperty.RegisterAttached(
        "Area", typeof(DropArea), typeof(FileDropBehavior), new PropertyMetadata(DropArea.Other));

    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public static DropArea GetArea(DependencyObject element) => (DropArea)element.GetValue(AreaProperty);
    public static void SetArea(DependencyObject element, DropArea value) => element.SetValue(AreaProperty, value);

    // 入力欄や一覧の上でも受け取れるよう、Previewで先に見る
    protected override void OnAttached()
    {
        AssociatedObject.AllowDrop = true;
        AssociatedObject.PreviewDragEnter += OnDragOver;
        AssociatedObject.PreviewDragOver += OnDragOver;
        AssociatedObject.PreviewDrop += OnDrop;
    }

    protected override void OnDetaching()
    {
        AssociatedObject.PreviewDragEnter -= OnDragOver;
        AssociatedObject.PreviewDragOver -= OnDragOver;
        AssociatedObject.PreviewDrop -= OnDrop;
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (Read(e) is not { } dropped) return;
        var accepts = Command?.CanExecute(dropped) == true;
        if (!accepts && dropped.Area != DropArea.ExeFile) return; // 一覧や入力欄自身に任せる
        e.Effects = accepts ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (Read(e) is not { } dropped) return;
        var accepts = Command?.CanExecute(dropped) == true;
        e.Handled = accepts || dropped.Area == DropArea.ExeFile;
        if (!accepts) return;
        // ドロップ元のエクスプローラーを待たせないよう、確認画面はドロップの処理が終わってから出す
        Dispatcher.BeginInvoke(() =>
        {
            Window.GetWindow(AssociatedObject)?.Activate();
            Command?.Execute(dropped);
        });
    }

    private static DroppedFiles? Read(DragEventArgs e)
        => e.Data.GetData(DataFormats.FileDrop) is string[] files ? new(files, AreaOf(e.OriginalSource as Visual)) : null;

    private static DropArea AreaOf(DependencyObject? part)
    {
        for (; part != null; part = VisualTreeHelper.GetParent(part))
        {
            if (GetArea(part) is not DropArea.Other and var area) return area;
        }
        return DropArea.Other;
    }
}
