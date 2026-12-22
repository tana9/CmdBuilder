using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Behaviors;

/// <summary>押すと、ボタンの下に自分の ContextMenu を開く。</summary>
public sealed class OpenMenuBehavior : Behavior<Button>
{
    protected override void OnAttached() => AssociatedObject.Click += OnClick;
    protected override void OnDetaching() => AssociatedObject.Click -= OnClick;

    private void OnClick(object sender, RoutedEventArgs e)
    {
        if (AssociatedObject.ContextMenu is not { } menu) return;
        menu.PlacementTarget = AssociatedObject;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }
}
