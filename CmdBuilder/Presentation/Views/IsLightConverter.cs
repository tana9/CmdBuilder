using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace CmdBuilder.Presentation.Views;

/// <summary>文字の色から、ライトの表示かを見分ける。表示の途中でWindowsの設定が変わっても、文字の色と一緒に切り替わる。</summary>
public sealed class IsLightConverter : IValueConverter
{
    // ハイコントラストでは、利用者の選んだ配色に手を加えない
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => !SystemParameters.HighContrast && value is SolidColorBrush { Color: var c } && c.R + c.G + c.B < 3 * 128;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
