using System.Windows.Media;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>
/// One row of the services list. Immutable — the panel rebuilds these whenever
/// <see cref="PeaController.Changed"/> fires (design spec §2.5).
/// </summary>
public sealed class ServiceRowViewModel(string refId, string displayName, ServiceSnapshot snapshot)
{
    public string RefId { get; } = refId;

    public string DisplayName { get; } = displayName;

    public string StateText { get; } = snapshot.State?.DisplayName ?? "—";

    /// <summary>
    /// Five colours per parent spec §7.1 — Idle green, Active blue, PausedOrHeld orange, Error
    /// red, Unknown grey. <see cref="ServiceSnapshot.IsStale"/> forces grey regardless of
    /// category (spec §7.5): a confidently-coloured but frozen value is the failure this guards.
    /// </summary>
    public Brush Dot { get; } = snapshot.IsStale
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
