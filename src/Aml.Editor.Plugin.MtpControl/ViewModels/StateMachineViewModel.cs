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
    public StateMachineViewModel(Func<ServiceCommand, Task> execute,
                                 Action<Exception> onError,
                                 Func<string, Brush?> resolveBrush,
                                 Func<ServiceCommand, string?> describeDisabledReason)
    {
        foreach (var state in ServiceStateMachine.AllStates)
            Boxes.Add(new StateBoxViewModel(state, execute, onError, resolveBrush, describeDisabledReason));
    }

    public ObservableCollection<StateBoxViewModel> Boxes { get; } = [];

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
