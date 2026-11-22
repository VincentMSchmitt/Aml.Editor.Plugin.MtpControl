using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.Converters;

/// <summary>Chip caption for a channel reading. Spec §3.4.</summary>
public sealed class ChannelAccessToLabelConverter : IValueConverter
{
    /// <summary>Converts the bound value for display.</summary>
    /// <param name="value">The bound value.</param>
    /// <param name="targetType">The binding target's type.</param>
    /// <param name="parameter">The converter parameter, if the binding supplies one.</param>
    /// <param name="culture">The binding's culture.</param>
    /// <returns>The converted value.</returns>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is ChannelAccess access
            ? access switch
            {
                ChannelAccess.Yours => "Yours",
                ChannelAccess.Automation => "\U0001F512 Automation",
                ChannelAccess.Unknown => "Unknown",
                _ => string.Empty,
            }
            : string.Empty;

    /// <summary>Not supported — this converter is one-way.</summary>
    /// <param name="value">The value from the binding target.</param>
    /// <param name="targetType">The source type to convert back to.</param>
    /// <param name="parameter">The converter parameter, if the binding supplies one.</param>
    /// <param name="culture">The binding's culture.</param>
    /// <returns>Never returns.</returns>
    /// <exception cref="NotSupportedException">Always.</exception>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>A channel that was never read shows no chip at all — absence of a reading is not a
/// fault and must not wear the error palette.</summary>
public sealed class ChannelAccessToVisibilityConverter : IValueConverter
{
    /// <summary>Converts the bound value for display.</summary>
    /// <param name="value">The bound value.</param>
    /// <param name="targetType">The binding target's type.</param>
    /// <param name="parameter">The converter parameter, if the binding supplies one.</param>
    /// <param name="culture">The binding's culture.</param>
    /// <returns>The converted value.</returns>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is ChannelAccess.NotRead or null ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Not supported — this converter is one-way.</summary>
    /// <param name="value">The value from the binding target.</param>
    /// <param name="targetType">The source type to convert back to.</param>
    /// <param name="parameter">The converter parameter, if the binding supplies one.</param>
    /// <param name="culture">The binding's culture.</param>
    /// <returns>Never returns.</returns>
    /// <exception cref="NotSupportedException">Always.</exception>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
