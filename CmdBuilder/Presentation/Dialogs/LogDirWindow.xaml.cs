using System.Windows;

namespace CmdBuilder.Presentation.Dialogs;

/// <summary>ログの出力先を尋ねる。</summary>
public partial class LogDirWindow : Window
{
    public LogDirWindow(LogDirViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
