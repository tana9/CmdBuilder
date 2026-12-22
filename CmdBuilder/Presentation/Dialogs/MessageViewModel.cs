using CmdBuilder.Presentation.Services;

using CommunityToolkit.Mvvm.Input;

namespace CmdBuilder.Presentation.Dialogs;

public enum MessageKind { Info, Question, Warning, Error }

public sealed partial class MessageViewModel(string message, MessageKind kind, int focused, IReadOnlyList<string> buttons, IClipboardService clipboard)
    : ChoiceViewModel(message, focused, buttons)
{
    public MessageKind Kind { get; } = kind;

    /// <summary>標準のメッセージボックスと同じく、内容をコピーできるようにする。</summary>
    [RelayCommand]
    private void Copy() => clipboard.SetText(Message);
}
