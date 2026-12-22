using CmdBuilder.Application;

namespace CmdBuilder.Presentation.ViewModels;

/// <summary>ウィンドウの位置と大きさを、次に開くときまで覚えておく。</summary>
public sealed class WindowPlacementViewModel(ISettingsStore settings)
{
    public (double Left, double Top, double Width, double Height, bool Maximized)? Load()
        => settings.Load().Window is { } w ? (w.Left, w.Top, w.Width, w.Height, w.Maximized) : null;

    public void Save(double left, double top, double width, double height, bool maximized)
        => settings.Save(settings.Load() with { Window = new(left, top, width, height, maximized) });
}
