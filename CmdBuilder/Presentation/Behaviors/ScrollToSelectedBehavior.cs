using System.Collections.Specialized;
using System.Windows.Controls;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Behaviors;

/// <summary>選んだ行が、いつも見えるようにする。</summary>
public sealed class ScrollToSelectedBehavior : Behavior<ListBox>
{
    protected override void OnAttached()
    {
        AssociatedObject.SelectionChanged += OnSelectionChanged;
        ((INotifyCollectionChanged)AssociatedObject.Items).CollectionChanged += OnItemsChanged;
    }

    protected override void OnDetaching()
    {
        AssociatedObject.SelectionChanged -= OnSelectionChanged;
        ((INotifyCollectionChanged)AssociatedObject.Items).CollectionChanged -= OnItemsChanged;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) => Scroll();

    // 選択を保ったまま並べ替えたときは SelectionChanged が来ない
    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Dispatcher.BeginInvoke(Scroll);

    private void Scroll()
    {
        if (AssociatedObject?.SelectedItem is { } item) AssociatedObject.ScrollIntoView(item);
    }
}
