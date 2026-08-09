using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.Converters;

/// <summary>Chip caption for a channel reading. Spec §3.4.</summary>
public sealed class ChannelAccessToLabelConverter : IValueConverter
{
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

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>A channel that was never read shows no chip at all — absence of a reading is not a
/// fault and must not wear the error palette.</summary>
public sealed class ChannelAccessToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is ChannelAccess.NotRead or null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
