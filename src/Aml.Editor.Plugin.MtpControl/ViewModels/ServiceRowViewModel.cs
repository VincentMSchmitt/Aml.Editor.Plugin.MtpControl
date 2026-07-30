using System.Windows.Media;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>
/// One row of the services list. Mutable and updated in place by <see cref="UpdateSnapshot"/> so
/// the ListBox's SelectedItem binding survives a live update — <c>PluginView.xaml</c> binds
/// SelectedItem against this collection, and WPF selection tracking depends on the bound object
/// staying the same instance across refreshes.
/// </summary>
public sealed class ServiceRowViewModel : ViewModelBase
{
    private string _stateText;
    private Brush _dot;

    public ServiceRowViewModel(string refId, string displayName, ServiceSnapshot snapshot)
    {
        RefId = refId;
        DisplayName = displayName;
        _stateText = DescribeState(snapshot);
        _dot = DescribeDot(snapshot);
    }

    public string RefId { get; }

    public string DisplayName { get; }

    public string StateText
    {
        get => _stateText;
        private set => SetField(ref _stateText, value);
    }

    /// <summary>
    /// Five colours per parent spec §7.1 — Idle green, Active blue, PausedOrHeld orange, Error
    /// red, Unknown grey. <see cref="ServiceSnapshot.IsStale"/> forces grey regardless of
    /// category (spec §7.5): a confidently-coloured but frozen value is the failure this guards.
    /// </summary>
    public Brush Dot
    {
        get => _dot;
        private set => SetField(ref _dot, value);
    }

    public void UpdateSnapshot(ServiceSnapshot snapshot)
    {
        StateText = DescribeState(snapshot);
        Dot = DescribeDot(snapshot);
    }

    private static string DescribeState(ServiceSnapshot snapshot) => snapshot.State?.DisplayName ?? "—";

    private static Brush DescribeDot(ServiceSnapshot snapshot) => snapshot.IsStale
        ? Brushes.Gray
        : (snapshot.State?.Category ?? StateCategory.Unknown) switch
        {
            StateCategory.Idle => Brushes.Green,
            StateCategory.Active => Brushes.DodgerBlue,
            StateCategory.PausedOrHeld => Brushes.Orange,
            StateCategory.Error => Brushes.Red,
            _ => Brushes.Gray
        };
}
