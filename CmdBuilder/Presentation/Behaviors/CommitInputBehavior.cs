using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Behaviors;

/// <summary>入力を終えて欄を離れたら、コマンドで確定する。別のアプリやメニューに移っただけなら、まだ入力の途中とみなす。</summary>
public sealed class CommitInputBehavior : Behavior<TextBox>
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
        nameof(Command), typeof(ICommand), typeof(CommitInputBehavior));

    /// <summary>入力欄を助ける部品か。ここに移っても、入力の途中とみなす。</summary>
    public static readonly DependencyProperty IsHelperProperty = DependencyProperty.RegisterAttached(
        "IsHelper", typeof(bool), typeof(CommitInputBehavior), new PropertyMetadata(false));

    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public static bool GetIsHelper(DependencyObject element) => (bool)element.GetValue(IsHelperProperty);
    public static void SetIsHelper(DependencyObject element, bool value) => element.SetValue(IsHelperProperty, value);

    protected override void OnAttached() => AssociatedObject.LostKeyboardFocus += OnLostFocus;
    protected override void OnDetaching() => AssociatedObject.LostKeyboardFocus -= OnLostFocus;

    private void OnLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is null or ContextMenu or MenuItem || (e.NewFocus is DependencyObject next && GetIsHelper(next))) return;
        if (Command?.CanExecute(null) == true) Command.Execute(null);
    }
}
