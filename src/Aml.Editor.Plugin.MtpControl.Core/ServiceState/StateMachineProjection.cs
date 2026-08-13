namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// Projects a service's live situation onto the 16 boxes of the state machine (spec §4.4, §4.5).
/// Pure: no WPF, no live objects, so the panel's entire "what can I click" decision is unit-tested
/// rather than eyeballed.
/// </summary>
public static class StateMachineProjection
{
    /// <summary>The three commands that require confirmation before they reach the PEA. Mirrors
    /// <c>ServiceDetailViewModel.ConfirmBeforeCommands</c>.</summary>
    private static readonly HashSet<ServiceCommand> Disruptive =
        [ServiceCommand.Hold, ServiceCommand.Stop, ServiceCommand.Abort];

    /// <summary>The one <c>ModeSnapshot.Active</c> reading under which the PEA accepts a command
    /// from this panel. Mirrors the third condition of <c>PeaController.CanIssueCommand</c>, which
    /// is the authority — this constant exists so the projection agrees with it rather than
    /// offering boxes the controller will reject.</summary>
    public const string OperatorMode = "Operator";

    /// <param name="active">The decoded <c>StateCur</c>, or null when nothing has been read yet.</param>
    /// <param name="armed">True in Control mode.</param>
    /// <param name="stale">True when the service's subscription has gone quiet.</param>
    /// <param name="permissions">The live <c>CommandEn</c> mask; null means nothing is permitted.</param>
    /// <param name="operationMode">The service's <c>ModeSnapshot.Active</c> operation mode.
    /// Anything but <see cref="OperatorMode"/> — including null, which is what the PEA reports
    /// before the first read or when it contradicts itself — refuses every command, because
    /// <c>PeaController.CanIssueCommand</c> would too.</param>
    public static IReadOnlyList<StateBox> Project(
        ServiceStateValue? active, bool armed, bool stale, CommandPermissions? permissions,
        string? operationMode)
    {
        // Monitor, stale, or no reading at all: names only. A stale service must match Monitor
        // exactly, because PeaController.CanIssueCommand already refuses it and the panel must not
        // offer buttons the controller will reject.
        var readOnly = !armed || stale || active is null;

        // Not folded into readOnly, deliberately. Automatic mode is a *refusal*, not an absence of
        // a command surface: the operator is armed and looking at a live service, so §4.5's
        // "Complete applies here and the PEA is refusing it" reading is the useful one, and it is
        // what carries DescribeDisabledReason's "switch to Operator" tooltip. Staleness reverts to
        // Monitor because there is nothing trustworthy left to annotate; a mode reading is not that.
        var modePermits = operationMode == OperatorMode;

        var boxes = new List<StateBox>(ServiceStateMachine.AllStates.Count);
        foreach (var state in ServiceStateMachine.AllStates)
        {
            if (active is { } current && state == current)
            {
                boxes.Add(new StateBox(state, NameOf(state), StateBoxKind.Active,
                                       ServiceCommand.None, IsRestingDestination: false));
                continue;
            }

            if (readOnly || active is not { } from || CommandInto(state, from) is not { } command)
            {
                boxes.Add(new StateBox(state, NameOf(state),
                                       readOnly ? StateBoxKind.StateName
                                                : StateBoxKind.StateNameUnreachable,
                                       ServiceCommand.None, IsRestingDestination: false));
                continue;
            }

            var kind = !modePermits || permissions?.Permits(command) != true
                ? StateBoxKind.CommandRefused
                : Disruptive.Contains(command) ? StateBoxKind.CommandDisruptive
                                               : StateBoxKind.Command;

            var diagramCategory =
                ServiceStateInfo.CategoryOf(ServiceStateMachine.RestingAfter(state));
            boxes.Add(new StateBox(state, LabelOf(command), kind, command,
                                   IsRestingDestination: false, diagramCategory));
        }

        return MarkRestingDestinations(boxes);
    }

    /// <summary>The command that lands on <paramref name="state"/> when the service is in
    /// <paramref name="from"/>, or null when none applies. At most one can match: every command has
    /// a single target, and where two share one (Start and Restart both target Starting) their
    /// scopes are disjoint.</summary>
    private static ServiceCommand? CommandInto(ServiceStateValue state, ServiceStateValue from)
    {
        foreach (var command in ServiceCommands.OperatorWritable)
            if (ServiceStateMachine.TargetOf(command) == state &&
                ServiceStateMachine.IsInScope(command, from))
                return command;
        return null;
    }

    /// <summary>A command lands on a transient state and the PEA moves on by itself, so the state
    /// it settles into is marked — that is where the operator actually ends up.</summary>
    private static IReadOnlyList<StateBox> MarkRestingDestinations(List<StateBox> boxes)
    {
        var destinations = boxes
            .Where(b => b.IsClickable)
            .Select(b => ServiceStateMachine.RestingAfter(b.State))
            .ToHashSet();

        for (var i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            // StateNameUnreachable only: a resting state is never a command's target (every target
            // is transient), and a read-only projection has no clickable boxes to rest from.
            if (box.Kind == StateBoxKind.StateNameUnreachable && destinations.Contains(box.State))
                boxes[i] = box with
                {
                    IsRestingDestination = true,
                    DiagramCategory = ServiceStateInfo.CategoryOf(box.State),
                };
        }

        return boxes;
    }

    private static string NameOf(ServiceStateValue state) => state.ToString().ToUpperInvariant();

    private static string LabelOf(ServiceCommand command) => command.ToString();
}
