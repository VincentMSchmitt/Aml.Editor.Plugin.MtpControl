using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Aml.Editor.Plugin.MtpControl.Converters;

/// <summary>
/// The endpoint picker only needs to show when there is an actual choice (design spec §3) — one
/// or zero declared servers auto-select or disable Connect instead.
/// </summary>
public sealed class CountGreaterThanOneToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int count && count > 1 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
