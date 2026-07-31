using System.Globalization;
using System.Windows.Data;
using Aml.Editor.Plugin.MtpControl.Core.Settings;

namespace Aml.Editor.Plugin.MtpControl.Converters;

public sealed class IdentityKindToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is IdentityKind kind && parameter is string target
        && Enum.TryParse<IdentityKind>(target, out var parsed) && kind == parsed;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true && parameter is string target && Enum.TryParse<IdentityKind>(target, out var parsed)
            ? parsed
            : Binding.DoNothing;
}
