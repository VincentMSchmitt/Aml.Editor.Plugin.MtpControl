using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;

namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>Who currently holds write access to a mode, decoded for display. Spec §3.4.</summary>
public enum ChannelAccess
{
    /// <summary>No reading yet. Renders as no chip at all — absence of data is not a fault, and
    /// dressing it in error red would cry wolf during every first poll interval.</summary>
    NotRead,
    Yours,
    Automation,
    Unknown,
}

/// <summary>One mode badge on a service row.</summary>
public readonly record struct ModeBadge(string Label, bool IsAccented);

/// <summary>
/// Everything a service row displays, derived from one snapshot. Spec §3.1–§3.5.
///
/// The procedure reading is split in two because spec §3.5 puts <em>only</em> the arrow and the
/// requested half in the pending palette. The row renders them as two adjacent runs, so the arrow
/// travels with <paramref name="RequestedProcedureText"/> rather than sitting between the two: a
/// run whose text is empty contributes nothing, which is what keeps the settled case from showing
/// a dangling arrow without the view needing a null check.
/// </summary>
public readonly record struct ServiceRowView(
    string StateText,
    StateCategory Category,
    bool IsStale,
    ModeBadge Operation,
    ModeBadge Source,
    string CurrentProcedureText,
    string RequestedProcedureText,
    bool HasPendingProcedure);

/// <summary>
/// Projects a <see cref="ServiceSnapshot"/> onto the two lines of a service row. Pure, so every
/// rule in spec §3 is unit-tested rather than inspected in a running panel.
/// </summary>
public static class ServiceRowProjection
{
    private const string None = "—";

    public static ServiceRowView Project(ServiceModel service, ServiceSnapshot snapshot)
    {
        var category = snapshot.State?.Category ?? StateCategory.Unknown;

        // Staleness suffixes the word and dims the row, but must NOT collapse the category to
        // grey: PeaSnapshot's contract is that the last-known value survives staleness, and a
        // stale Active service would otherwise look identical to a healthy Idle one.
        var stateText = snapshot.State?.DisplayName ?? None;
        if (snapshot.IsStale && snapshot.State is not null) stateText += " (stale)";

        var pending = snapshot.Procedure.RequestedId is { } requested &&
                      requested != snapshot.Procedure.CurrentId;

        return new ServiceRowView(
            stateText,
            category,
            snapshot.IsStale,
            OperationBadge(snapshot.OperationMode),
            SourceBadge(snapshot.SourceMode),
            NameOf(service, snapshot.Procedure.CurrentId),
            pending ? $"→ {NameOf(service, snapshot.Procedure.RequestedId)}" : string.Empty,
            pending);
    }

    /// <summary>Accented only for <c>Operator</c> — the one mode in which this panel's own commands
    /// can do anything, so it is the operator-relevant signal on the row.</summary>
    private static ModeBadge OperationBadge(ModeSnapshot mode) => mode.Active switch
    {
        "Operator" => new ModeBadge("Oper", IsAccented: true),
        "Automatic" => new ModeBadge("Auto", IsAccented: false),
        "Off" => new ModeBadge("Off", IsAccented: false),
        _ => new ModeBadge(None, IsAccented: false),
    };

    private static ModeBadge SourceBadge(ModeSnapshot mode) => mode.Active switch
    {
        "Int" => new ModeBadge("Int", IsAccented: false),
        "Ext" => new ModeBadge("Ext", IsAccented: false),
        _ => new ModeBadge(None, IsAccented: false),
    };

    /// <summary>An id with no matching procedure renders as the bare number rather than being
    /// hidden — the operator can still act on a number they can see. <c>0</c> is the MTP's
    /// reserved "no procedure selected" value (see <see cref="Mtp.ProcedureModel"/>), so it renders
    /// as <c>Unset</c> rather than a number no procedure will ever actually declare.</summary>
    private static string NameOf(ServiceModel service, int? id)
    {
        if (id is not { } value) return None;
        if (value == 0) return "Unset";
        return service.Procedures.FirstOrDefault(p => p.ProcedureId == value)?.Name
               ?? value.ToString();
    }

    public static ChannelAccess AccessOf(ChannelInfo? channel) => channel switch
    {
        null => ChannelAccess.NotRead,
        { IsRecognised: false } => ChannelAccess.Unknown,
        { Value: 0 } => ChannelAccess.Yours,
        _ => ChannelAccess.Automation,
    };
}
