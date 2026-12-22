using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.Dialogs;

/// <summary>押せるボタンの1つ。</summary>
/// <param name="IsDefault">最初に選んでおくか。Enterで押される。</param>
/// <param name="IsCancel">Esc でも押せるか。</param>
public sealed record Choice(string Text, bool IsDefault, bool IsCancel, IRelayCommand Command);

/// <summary>並んだボタンのどれかを押して答える確認画面。</summary>
public abstract class ChoiceViewModel : ObservableObject
{
    /// <param name="focused">最初に選んでおくボタンの位置。</param>
    /// <param name="buttons">最後のボタンは Esc でも押せる。</param>
    protected ChoiceViewModel(string message, int focused, IReadOnlyList<string> buttons)
    {
        Message = message;
        Choices = [.. buttons.Select((text, n) => new Choice(text, n == focused, n == buttons.Count - 1, new RelayCommand(() => Choose(n))))];
    }

    public string Message { get; }
    public IReadOnlyList<Choice> Choices { get; }

    /// <summary>押されたボタンの位置。押さずに閉じたら -1。</summary>
    public int Answer { get; private set; } = -1;

    /// <summary>答えが決まったので、画面を閉じてほしい。</summary>
    public event EventHandler? CloseRequested;

    private void Choose(int index)
    {
        Answer = index;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
