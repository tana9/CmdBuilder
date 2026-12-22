using System.Windows;
using System.Windows.Controls;

using CmdBuilder.Presentation.ViewModels;

using Microsoft.Xaml.Behaviors;

namespace CmdBuilder.Presentation.Views;

/// <summary>実行ログを入力欄に書き足す。長いログを文字列で持って差し替えると遅いため、バインディングにしない。</summary>
public sealed class LogOutputBehavior : Behavior<TextBox>
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(TestRunViewModel), typeof(LogOutputBehavior),
        new PropertyMetadata(null, (d, e) => ((LogOutputBehavior)d).Listen((TestRunViewModel?)e.OldValue, (TestRunViewModel?)e.NewValue)));

    public TestRunViewModel? Source { get => (TestRunViewModel?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }

    private void Listen(TestRunViewModel? before, TestRunViewModel? after)
    {
        if (before != null)
        {
            before.LogCleared -= Clear;
            before.LogAppended -= Append;
        }
        if (after != null)
        {
            after.LogCleared += Clear;
            after.LogAppended += Append;
        }
    }

    private void Clear() => AssociatedObject?.Clear();

    private void Append(string line)
    {
        AssociatedObject?.AppendText(line + Environment.NewLine);
        AssociatedObject?.ScrollToEnd();
    }
}
