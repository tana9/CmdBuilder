using System.Windows;
using System.Windows.Controls;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Behaviors;

/// <summary>見せている相手が替わったら、先頭に戻す。</summary>
public sealed class ScrollToTopBehavior : Behavior<ScrollViewer>
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(object), typeof(ScrollToTopBehavior),
        new PropertyMetadata(null, (d, _) => ((ScrollToTopBehavior)d).AssociatedObject?.ScrollToTop()));

    public object? Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
}
