using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Behaviors;

/// <summary>キーをコマンドにつなぐ。標準の InputBindings と違い、中の部品がそのキーを使うより先に受け取る。</summary>
[ContentProperty(nameof(Keys))]
public sealed class ShortcutKeysBehavior : Behavior<UIElement>
{
    private static readonly DependencyPropertyKey KeysPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(Keys), typeof(FreezableCollection<ShortcutKey>), typeof(ShortcutKeysBehavior), new PropertyMetadata());

    public static readonly DependencyProperty KeysProperty = KeysPropertyKey.DependencyProperty;

    public ShortcutKeysBehavior() => SetValue(KeysPropertyKey, new FreezableCollection<ShortcutKey>());

    public FreezableCollection<ShortcutKey> Keys => (FreezableCollection<ShortcutKey>)GetValue(KeysProperty);

    protected override void OnAttached() => AssociatedObject.PreviewKeyDown += OnPreviewKeyDown;
    protected override void OnDetaching() => AssociatedObject.PreviewKeyDown -= OnPreviewKeyDown;

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // Altを押しているあいだ、本来のキーは SystemKey に入る
        var pressed = e.Key == Key.System ? e.SystemKey : e.Key;
        if (Keys.FirstOrDefault(k => k.Key == pressed && k.Modifiers == Keyboard.Modifiers) is not { } key) return;
        if (key.LeavesToInput && Keyboard.FocusedElement is TextBox { IsReadOnly: false }) return;
        if (key.Command?.CanExecute(key.CommandParameter) == true) key.Command.Execute(key.CommandParameter);
        e.Handled = true;
    }
}

public sealed class ShortcutKey : KeyBinding
{
    /// <summary>文字を入力しているあいだは、入力欄自身に任せるか。</summary>
    public bool LeavesToInput { get; set; }

    protected override Freezable CreateInstanceCore() => new ShortcutKey();
}
