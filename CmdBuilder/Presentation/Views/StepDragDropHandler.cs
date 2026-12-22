using System.Windows;

using CmdBuilder.Presentation.ViewModels;

using GongSolutions.Wpf.DragDrop;

namespace CmdBuilder.Presentation.Views;

/// <summary>一覧の行の並べ替えと、エクスプローラーからのファイルのドロップ。</summary>
public sealed class StepDragDropHandler : DefaultDragHandler, IDropTarget
{
    public override bool CanStartDrag(IDragInfo dragInfo) => ViewModelOf(dragInfo.VisualSource) is { Editor.CanEdit: true } && dragInfo.SourceItem is StepViewModel;

    public void DragOver(IDropInfo dropInfo)
    {
        dropInfo.Effects = ViewModelOf(dropInfo.VisualTarget) is not { Editor.CanEdit: true } ? DragDropEffects.None
            : Rows(dropInfo) != null ? DragDropEffects.Move
            : Files(dropInfo) != null ? DragDropEffects.Copy
            : DragDropEffects.None;
        dropInfo.DropTargetAdorner = dropInfo.Effects == DragDropEffects.None ? null : DropTargetAdorners.Insert;
    }

    public void Drop(IDropInfo dropInfo)
    {
        if (ViewModelOf(dropInfo.VisualTarget) is not { } vm) return;
        var index = dropInfo.InsertIndex;
        if (Rows(dropInfo) is { } rows)
        {
            vm.Steps.Drop(rows, index);
            return;
        }
        if (Files(dropInfo) is not { } files) return;

        // ドロップ元のエクスプローラーを待たせないよう、確認画面はドロップの処理が終わってから出す
        var target = dropInfo.VisualTarget;
        target.Dispatcher.BeginInvoke(() =>
        {
            Window.GetWindow(target)?.Activate();
            vm.DropFiles(files, index);
        });
    }

    private static MainViewModel? ViewModelOf(UIElement? list) => (list as FrameworkElement)?.DataContext as MainViewModel;

    // 1行なら行そのもの、複数行なら List<object> が届く
    private static IReadOnlyList<StepViewModel>? Rows(IDropInfo dropInfo) => dropInfo.Data switch
    {
        StepViewModel step => [step],
        IEnumerable<object> items when items.All(i => i is StepViewModel) => [.. items.Cast<StepViewModel>()],
        _ => null,
    };

    private static string[]? Files(IDropInfo dropInfo)
        => (dropInfo.Data as IDataObject)?.GetData(DataFormats.FileDrop) as string[];
}
