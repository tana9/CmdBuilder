using System.Windows;

namespace CmdBuilder.Presentation.Dialogs;

/// <summary>テーマに合わせて表示するメッセージ。標準のメッセージボックスはダークにならない。</summary>
public partial class MessageWindow : Window
{
    public MessageWindow(MessageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
