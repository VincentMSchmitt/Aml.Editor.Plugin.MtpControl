namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// The service state machine of VDI/VDE/NAMUR 2658 Blatt 4, figure 3 (p. 12): which states are
/// transient, and which states each command may be issued from.
///
/// <para>The layers in the figure are encoded as <b>sets of states</b>, deliberately. Layer 2 is
/// not a rectangle there — it steps down to include <see cref="ServiceStateValue.Unholding"/> while
/// leaving <see cref="ServiceStateValue.Held"/> and <see cref="ServiceStateValue.Holding"/> in
/// layer 3 — so any "rows above the line" or ordered-range shortcut produces a wrong answer for
/// Unholding. Semantically the figure is right: a service on its way back to Execute can still be
/// held, one already Held cannot.</para>
///
/// <para>This type answers scope only. Whether a command is actually permitted right now is the
/// PEA's call, read from <see cref="CommandPermissions"/>. Both must agree before a command is
/// offered, which is what keeps a mistake here fail-safe: a wrong entry can hide a command the PEA
/// would have accepted, never enable one it refuses.</para>
/// </summary>
public static class ServiceStateMachine
{
    /// <summary>The 16 real states, in figure-3 reading order. <c>Undefined</c> is excluded — it is
    /// the absence of a reading, not a state the machine can occupy.</summary>
    public static IReadOnlyList<ServiceStateValue> AllStates { get; } =
    [
        ServiceStateValue.Idle,      ServiceStateValue.Starting,  ServiceStateValue.Execute,
        ServiceStateValue.Completing, ServiceStateValue.Completed,
        ServiceStateValue.Pausing,   ServiceStateValue.Paused,    ServiceStateValue.Resuming,
        ServiceStateValue.Holding,   ServiceStateValue.Held,      ServiceStateValue.Unholding,
        ServiceStateValue.Stopping,  ServiceStateValue.Stopped,
        ServiceStateValue.Aborting,  ServiceStateValue.Aborted,
        ServiceStateValue.Resetting,
    ];

    private static readonly HashSet<ServiceStateValue> TransientStates =
    [
        ServiceStateValue.Starting, ServiceStateValue.Stopping,  ServiceStateValue.Holding,
        ServiceStateValue.Pausing,  ServiceStateValue.Resuming,  ServiceStateValue.Unholding,
        ServiceStateValue.Resetting, ServiceStateValue.Completing, ServiceStateValue.Aborting,
    ];

    /// <summary>Layer 1 of figure 3 — the scope of <see cref="ServiceCommand.Complete"/>.</summary>
    private static readonly HashSet<ServiceStateValue> Layer1 =
    [
        ServiceStateValue.Execute, ServiceStateValue.Pausing,
        ServiceStateValue.Paused,  ServiceStateValue.Resuming,
    ];

    /// <summary>Layer 2 — <see cref="ServiceCommand.Hold"/>. Note Unholding, not Held.</summary>
    private static readonly HashSet<ServiceStateValue> Layer2 =
    [
        .. Layer1,
        ServiceStateValue.Starting, ServiceStateValue.Completing, ServiceStateValue.Unholding,
    ];

    /// <summary>Layer 3 — <see cref="ServiceCommand.Stop"/>.</summary>
    private static readonly HashSet<ServiceStateValue> Layer3 =
        [.. Layer2, ServiceStateValue.Holding, ServiceStateValue.Held];

    /// <summary>Layer 4 — <see cref="ServiceCommand.Abort"/>.</summary>
    private static readonly HashSet<ServiceStateValue> Layer4 =
        [.. Layer3, ServiceStateValue.Stopping, ServiceStateValue.Stopped];

    private static readonly Dictionary<ServiceCommand, HashSet<ServiceStateValue>> Scope = new()
    {
        [ServiceCommand.Complete] = Layer1,
        [ServiceCommand.Hold] = Layer2,
        [ServiceCommand.Stop] = Layer3,
        [ServiceCommand.Abort] = Layer4,
        [ServiceCommand.Start] = [ServiceStateValue.Idle],
        [ServiceCommand.Restart] = [ServiceStateValue.Execute],
        [ServiceCommand.Pause] = [ServiceStateValue.Execute],
        [ServiceCommand.Resume] = [ServiceStateValue.Paused],
        [ServiceCommand.Unhold] = [ServiceStateValue.Held],
        [ServiceCommand.Reset] = [ServiceStateValue.Completed, ServiceStateValue.Stopped,
                                     ServiceStateValue.Aborted],
    };

    private static readonly Dictionary<ServiceCommand, ServiceStateValue> Targets = new()
    {
        [ServiceCommand.Start] = ServiceStateValue.Starting,
        [ServiceCommand.Restart] = ServiceStateValue.Starting,
        [ServiceCommand.Pause] = ServiceStateValue.Pausing,
        [ServiceCommand.Resume] = ServiceStateValue.Resuming,
        [ServiceCommand.Hold] = ServiceStateValue.Holding,
        [ServiceCommand.Unhold] = ServiceStateValue.Unholding,
        [ServiceCommand.Stop] = ServiceStateValue.Stopping,
        [ServiceCommand.Abort] = ServiceStateValue.Aborting,
        [ServiceCommand.Complete] = ServiceStateValue.Completing,
        [ServiceCommand.Reset] = ServiceStateValue.Resetting,
    };

    private static readonly Dictionary<ServiceStateValue, ServiceStateValue> Resting = new()
    {
        [ServiceStateValue.Starting] = ServiceStateValue.Execute,
        [ServiceStateValue.Completing] = ServiceStateValue.Completed,
        [ServiceStateValue.Pausing] = ServiceStateValue.Paused,
        [ServiceStateValue.Resuming] = ServiceStateValue.Execute,
        [ServiceStateValue.Holding] = ServiceStateValue.Held,
        [ServiceStateValue.Unholding] = ServiceStateValue.Execute,
        [ServiceStateValue.Stopping] = ServiceStateValue.Stopped,
        [ServiceStateValue.Aborting] = ServiceStateValue.Aborted,
        [ServiceStateValue.Resetting] = ServiceStateValue.Idle,
    };

    /// <summary>Whether a state is one the PEA leaves on its own, with no operator involvement.</summary>
    /// <param name="state">The state to test.</param>
    /// <returns>True for a transitional state such as Starting or Stopping.</returns>
    public static bool IsTransient(ServiceStateValue state) => TransientStates.Contains(state);

    /// <summary>The states a command may be issued from, per VDI/VDE/NAMUR 2658 Blatt 4.</summary>
    /// <param name="command">The command to look up.</param>
    /// <returns>Its scope, or an empty set for a command with none.</returns>
    public static IReadOnlySet<ServiceStateValue> IssuableFrom(ServiceCommand command) =>
        Scope.TryGetValue(command, out var states) ? states : new HashSet<ServiceStateValue>();

    /// <summary>
    /// Whether a command is in scope from a state. Only half the gate — the PEA's live
    /// <c>CommandEn</c> mask must permit it too, so a wrong entry here can only hide a command,
    /// never offer one the PEA would refuse.
    /// </summary>
    /// <param name="command">The command to test.</param>
    /// <param name="from">The state the service is currently in.</param>
    /// <returns>True when the standard allows this command from this state.</returns>
    public static bool IsInScope(ServiceCommand command, ServiceStateValue from) =>
        Scope.TryGetValue(command, out var states) && states.Contains(from);

    /// <summary>The state a command moves the service into. Every command has exactly one.</summary>
    public static ServiceStateValue TargetOf(ServiceCommand command) =>
        Targets.TryGetValue(command, out var target) ? target : ServiceStateValue.Undefined;

    /// <summary>Where a transient state settles once the PEA finishes with it. Returns the input
    /// unchanged for a non-transient state.</summary>
    public static ServiceStateValue RestingAfter(ServiceStateValue transient) =>
        Resting.TryGetValue(transient, out var resting) ? resting : transient;
}
