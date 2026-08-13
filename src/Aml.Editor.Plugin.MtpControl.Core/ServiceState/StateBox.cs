namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>How one box of the state machine renders. Spec §4.4, §4.5.</summary>
public enum StateBoxKind
{
    /// <summary>The service is in this state right now.</summary>
    Active,
    /// <summary>The whole machine is read-only — Monitor mode, a stale service, or no reading at
    /// all. Shows the state's own name in the neutral palette (spec §4.4). Distinct from
    /// <see cref="StateNameUnreachable"/> on purpose: Monitor is not a dimmed preview of Control,
    /// so its state names are *not* muted, and the view has to be able to tell the two apart.</summary>
    StateName,
    /// <summary>The command surface is live, but nothing leads here from the active state. Shows
    /// the state's own name muted (spec §4.5), so the boxes that did become commands carry the
    /// diagram's emphasis.</summary>
    StateNameUnreachable,
    /// <summary>Reachable and permitted; shows the command word and is clickable.</summary>
    Command,
    /// <summary>Reachable and permitted, but needs confirmation first (Hold, Stop, Abort).</summary>
    CommandDisruptive,
    /// <summary>In scope for the active state, but <c>CommandEn</c> refuses it right now. The
    /// command word stays legible: "Complete applies here and the PEA is refusing it" is more
    /// useful than hiding that the command was ever relevant.</summary>
    CommandRefused,
}

/// <summary>
/// One box of the rendered state machine. <paramref name="Label"/> is either the state's own name
/// in caps or the command word that leads here — never both, and never "go to HOLDING": a clickable
/// box always reads as a verb, honouring <see cref="ServiceCommands.OperatorWritable"/>'s rule that
/// an automatic transition is displayed as a state and never offered as a button.
/// </summary>
/// <param name="DiagramCategory">The category this diagram paints the box with — <see
/// cref="ServiceStateInfo.CategoryOf"/> of the state a command box leads to, or of a
/// resting-destination box's own state; null everywhere else.</param>
public readonly record struct StateBox(
    ServiceStateValue State,
    string Label,
    StateBoxKind Kind,
    ServiceCommand Command,
    bool IsRestingDestination,
    StateCategory? DiagramCategory = null)
{
    public bool IsClickable => Kind is StateBoxKind.Command or StateBoxKind.CommandDisruptive;
}
