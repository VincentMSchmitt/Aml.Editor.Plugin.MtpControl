using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.Core.Pea;

/// <summary>Every service's live state, keyed by <c>ServiceModel.RefId</c>.</summary>
public sealed record PeaSnapshot(IReadOnlyDictionary<string, ServiceSnapshot> ByServiceRefId);

/// <summary>
/// One service's live state. Every field keeps its last-known value even while
/// <paramref name="IsStale"/> is true (design spec §2.4) — staleness greys the panel, it does not
/// discard what was last known.
/// </summary>
/// <param name="State">The decoded <c>StateCur</c> reading, or null before the first one.</param>
/// <param name="Procedure">Which procedure is running and which has been requested.</param>
/// <param name="OperationMode">The Off/Operator/Automatic group and its write-access channel.</param>
/// <param name="SourceMode">The Internal/External group and its write-access channel.</param>
/// <param name="IsStale">True when the subscription has stopped delivering; values are last-known.</param>
/// <param name="CommandEn">The live permission mask, or null before the first reading.</param>
public sealed record ServiceSnapshot(
    ServiceStateInfo? State,
    ProcedureSnapshot Procedure,
    ModeSnapshot OperationMode,
    ModeSnapshot SourceMode,
    bool IsStale,
    CommandPermissions? CommandEn)
{
    /// <summary>Extracted but never subscribed to yet — before the first connect.</summary>
    public static ServiceSnapshot Empty { get; } =
        new(null, new ProcedureSnapshot(null, null), ModeSnapshot.Empty, ModeSnapshot.Empty,
            IsStale: true, CommandEn: null);
}

/// <summary>Which procedure a service is running, and which has been asked for.</summary>
/// <param name="CurrentId">The running procedure's id, or null if none is reported.</param>
/// <param name="RequestedId">The requested procedure's id; differs from current while a change is pending.</param>
public sealed record ProcedureSnapshot(int? CurrentId, int? RequestedId);

/// <summary>
/// One mode group: which of its Off/Operator/Automatic (or Int/Ext) flags is active, plus the
/// separate StateChannel/SrcChannel read-only indicator of who currently holds write access.
/// <paramref name="Active"/> is null before the first value, or when zero or more than one of the
/// flags reports true at once — a PEA violating its own invariant is shown as unknown, never
/// guessed.
/// </summary>
public sealed record ModeSnapshot(string? Active, ChannelInfo? Channel)
{
    /// <summary>Nothing read yet: no active flag and no channel indicator.</summary>
    public static ModeSnapshot Empty { get; } = new(null, null);
}
