using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Behaviors;

/// <summary>この部品に移る。入力欄なら、続きを入力できるよう末尾に置く。</summary>
public sealed class FocusAction : TriggerAction<UIElement>
{
    /// <summary>末尾に置く代わりに、すべて選ぶか。</summary>
    public bool SelectsAll { get; set; }

    /// <summary>移るか。いくつかの部品のうち、1つだけに移るときに使う。</summary>
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(FocusAction), new PropertyMetadata(true));

    public bool IsActive { get => (bool)GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }

    // 表示が整ってからでないと、まだ見えていない部品には移れない
    protected override void Invoke(object parameter)
    {
        if (IsActive) Dispatcher.BeginInvoke(Focus, DispatcherPriority.Input);
    }

    private void Focus()
    {
        AssociatedObject.Focus();
        if (AssociatedObject is not TextBox input) return;
        if (SelectsAll) input.SelectAll();
        else input.CaretIndex = input.Text.Length;
    }
}
