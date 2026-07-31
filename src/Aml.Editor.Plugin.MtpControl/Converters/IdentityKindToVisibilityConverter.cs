using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Aml.Editor.Plugin.MtpControl.Core.Settings;

namespace Aml.Editor.Plugin.MtpControl.Converters;

public sealed class IdentityKindToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is IdentityKind kind && parameter is string target
        && Enum.TryParse<IdentityKind>(target, out var parsed) && kind == parsed
            ? Visibility.Visible
            : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
