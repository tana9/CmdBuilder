using System.Windows;

namespace CmdBuilder.Presentation.Dialogs;

/// <summary>cmdを更新する前に、注意点と変わる行を見せる。</summary>
public partial class UpdateWindow : Window
{
    public UpdateWindow(UpdateViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
