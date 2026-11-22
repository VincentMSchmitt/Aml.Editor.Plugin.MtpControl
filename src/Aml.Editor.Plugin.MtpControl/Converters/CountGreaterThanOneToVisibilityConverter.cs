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
    /// <summary>Converts the bound value for display.</summary>
    /// <param name="value">The bound value.</param>
    /// <param name="targetType">The binding target's type.</param>
    /// <param name="parameter">The converter parameter, if the binding supplies one.</param>
    /// <param name="culture">The binding's culture.</param>
    /// <returns>The converted value.</returns>
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int count && count > 1 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Not supported — this converter is one-way.</summary>
    /// <param name="value">The value from the binding target.</param>
    /// <param name="targetType">The source type to convert back to.</param>
    /// <param name="parameter">The converter parameter, if the binding supplies one.</param>
    /// <param name="culture">The binding's culture.</param>
    /// <returns>Never returns.</returns>
    /// <exception cref="NotSupportedException">Always.</exception>
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
