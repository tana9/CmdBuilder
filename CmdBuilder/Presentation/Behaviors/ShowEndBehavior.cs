using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Behaviors;

/// <summary>入力していないあいだは、末尾を見せる。長いパスでも、ファイルの名前が分かるようにする。</summary>
public sealed class ShowEndBehavior : Behavior<TextBox>
{
    protected override void OnAttached()
    {
        AssociatedObject.Loaded += OnChanged;
        AssociatedObject.TextChanged += OnChanged;
        AssociatedObject.SizeChanged += OnChanged;
        AssociatedObject.LostFocus += OnChanged;
    }

    protected override void OnDetaching()
    {
        AssociatedObject.Loaded -= OnChanged;
        AssociatedObject.TextChanged -= OnChanged;
        AssociatedObject.SizeChanged -= OnChanged;
        AssociatedObject.LostFocus -= OnChanged;
    }

    // 文字の幅は、並べ終わるまで決まらない
    private void OnChanged(object sender, RoutedEventArgs e) => Dispatcher.BeginInvoke(ShowEnd, DispatcherPriority.Loaded);

    private void ShowEnd()
    {
        if (AssociatedObject is { IsFocused: false } input) input.ScrollToHorizontalOffset(input.ExtentWidth);
    }
}
