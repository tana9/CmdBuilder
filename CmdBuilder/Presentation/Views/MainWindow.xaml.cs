using System.Windows;

using CmdBuilder.Presentation.ViewModels;

namespace CmdBuilder.Presentation.Views;

/// <summary>処理は置かない。操作はViewModelのコマンドへ、画面部品に触れる動きはBehaviorへ書く。</summary>
public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
