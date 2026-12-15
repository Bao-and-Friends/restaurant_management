using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace RestaurantModern.Styles;

public static class ButtonProgress
{
    public static readonly DependencyProperty IsBusyProperty = DependencyProperty.RegisterAttached(
        "IsBusy", typeof(bool), typeof(ButtonProgress), new PropertyMetadata(false));

    public static bool GetIsBusy(DependencyObject control) => (bool)control.GetValue(IsBusyProperty);
    public static void SetIsBusy(DependencyObject control, bool value) => control.SetValue(IsBusyProperty, value);

    public static readonly DependencyProperty BusyTextProperty = DependencyProperty.RegisterAttached(
        "BusyText", typeof(string), typeof(ButtonProgress), new PropertyMetadata("Đang xử lý…"));

    public static string GetBusyText(DependencyObject control) => (string)control.GetValue(BusyTextProperty);
    public static void SetBusyText(DependencyObject control, string value) => control.SetValue(BusyTextProperty, value);
}

public sealed class CommandBusyConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        => values is [true, var executingParameter, var buttonParameter]
           && Equals(executingParameter, buttonParameter);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
