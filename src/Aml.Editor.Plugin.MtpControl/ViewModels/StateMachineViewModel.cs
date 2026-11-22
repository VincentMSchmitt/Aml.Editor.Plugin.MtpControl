using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>
/// The 16 boxes, created once and updated in place. The collection is never cleared and rebuilt:
/// the states are fixed, and rebuilding would drop focus and restart animations on every poll tick.
/// </summary>
public sealed class StateMachineViewModel : ViewModelBase
{
    /// <summary>Creates one box per state in the standard's machine.</summary>
    /// <param name="execute">Issues a command when a clickable box is clicked.</param>
    /// <param name="onError">Receives any exception issuing a command throws.</param>
    /// <param name="resolveBrush">Resolves a theme brush by key, so boxes follow the host's theme.</param>
    /// <param name="describeDisabledReason">Explains why a box is not clickable, for its tooltip.</param>
    public StateMachineViewModel(Func<ServiceCommand, Task> execute,
                                 Action<Exception> onError,
                                 Func<string, Brush?> resolveBrush,
                                 Func<ServiceCommand, string?> describeDisabledReason)
    {
        foreach (var state in ServiceStateMachine.AllStates)
            Boxes.Add(new StateBoxViewModel(state, execute, onError, resolveBrush, describeDisabledReason));
    }

    /// <summary>The boxes, created once at construction and updated in place thereafter.</summary>
    public ObservableCollection<StateBoxViewModel> Boxes { get; } = [];

    /// <summary>Updates every box against the service's latest reading.</summary>
    /// <param name="active">The state the service is in, or null if none has been read.</param>
    /// <param name="activeCategory">That state's category, which drives the highlight colour.</param>
    /// <param name="armed">Whether the panel is armed for control.</param>
    /// <param name="stale">Whether the reading has gone stale, which disables every box.</param>
    /// <param name="permissions">The PEA's live <c>CommandEn</c> mask.</param>
    /// <param name="operationMode">The service's live <c>ModeSnapshot.Active</c>. Threaded through
    /// because <c>PeaController.CanIssueCommand</c> requires Operator mode, and a box the
    /// controller would reject must not render as clickable.</param>
    public void Update(ServiceStateValue? active, StateCategory activeCategory,
                       bool armed, bool stale, CommandPermissions? permissions,
                       string? operationMode)
    {
        var projected =
            StateMachineProjection.Project(active, armed, stale, permissions, operationMode);
        for (var i = 0; i < Boxes.Count; i++)
        {
            Debug.Assert(Boxes[i].State == projected[i].State);
            Boxes[i].ActiveCategory = activeCategory;
            Boxes[i].Update(projected[i]);
        }
    }

    /// <summary>Re-reads every box's brushes after the palette changed underneath them.</summary>
    public void RefreshBrushes()
    {
        foreach (var box in Boxes) box.RefreshBrushes();
    }
}
