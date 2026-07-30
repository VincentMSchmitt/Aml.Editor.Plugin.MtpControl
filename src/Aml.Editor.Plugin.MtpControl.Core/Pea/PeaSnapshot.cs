using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.Core.Pea;

/// <summary>Every service's live state, keyed by <c>ServiceModel.RefId</c>.</summary>
public sealed record PeaSnapshot(IReadOnlyDictionary<string, ServiceSnapshot> ByServiceRefId);

/// <summary>
/// One service's live state. Every field keeps its last-known value even while
/// <paramref name="IsStale"/> is true (design spec §2.4) — staleness greys the panel, it does not
/// discard what was last known.
/// </summary>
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
    public static ModeSnapshot Empty { get; } = new(null, null);
}
