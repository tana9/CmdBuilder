using System.Windows.Threading;

using CommunityToolkit.Mvvm.ComponentModel;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>うまくいったことを画面の隅に短く出す。閉じる操作はいらない。</summary>
public sealed partial class NoticeViewModel : ObservableObject
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(6) };

    public NoticeViewModel() => _timer.Tick += (_, _) => Hide();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVisible))]
    public partial string Message { get; private set; } = "";

    public bool IsVisible => Message != "";

    public void Show(string message)
    {
        Message = message;
        _timer.Stop();
        _timer.Start();
    }

    private void Hide()
    {
        _timer.Stop();
        Message = "";
    }
}
