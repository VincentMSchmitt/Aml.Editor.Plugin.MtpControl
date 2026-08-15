using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.ServiceState;

/// <summary>Spec §3.1–§3.5.</summary>
public class ServiceRowProjectionTests
{
    /// <summary>Both models are positional records, and DisplayName is computed from
    /// TagName/ElementName rather than settable.</summary>
    private static ServiceModel Service(params (string Name, int Id)[] procedures) =>
        new(ElementName: "Dosieren",
            ElementId: "irrelevant",
            RefId: "svc-1",
            TagName: null,
            TagDescription: null,
            Procedures: procedures
                .Select(p => new ProcedureModel(
                    Name: p.Name,
                    ProcedureId: p.Id,
                    IsSelfCompleting: false,
                    Classification: null,
                    RefId: $"proc-{p.Id}",
                    Nodes: new Dictionary<string, NodeRef>()))
                .ToList(),
            Nodes: new Dictionary<string, NodeRef>());

    private static ServiceSnapshot Snapshot(
        ServiceStateValue? state = null,
        int? currentProcedure = null, int? requestedProcedure = null,
        string? operationMode = null, string? sourceMode = null,
        bool isStale = false) =>
        new(state is { } s ? ServiceStateInfo.From((uint)s) : null,
            new ProcedureSnapshot(currentProcedure, requestedProcedure),
            new ModeSnapshot(operationMode, null),
            new ModeSnapshot(sourceMode, null),
            isStale,
            CommandPermissions.From(0));

    // ---- §3.1 state text and category ----------------------------------------

    [Fact]
    public void A_null_state_reads_as_an_em_dash_and_classifies_Unknown()
    {
        var row = ServiceRowProjection.Project(Service(), Snapshot());
        Assert.Equal("—", row.StateText);
        Assert.Equal(StateCategory.Unknown, row.Category);
    }

    [Fact]
    public void A_known_state_uses_its_display_name_and_category()
    {
        var row = ServiceRowProjection.Project(Service(), Snapshot(ServiceStateValue.Execute));
        Assert.Equal("Execute", row.StateText);
        Assert.Equal(StateCategory.Active, row.Category);
    }

    // ---- §3.2 staleness -------------------------------------------------------

    [Fact]
    public void A_stale_service_is_suffixed_but_keeps_its_category()
    {
        var row = ServiceRowProjection.Project(
            Service(), Snapshot(ServiceStateValue.Execute, isStale: true));

        Assert.True(row.IsStale);
        Assert.Equal("Execute (stale)", row.StateText);
        // the dot must NOT collapse to grey — that would make a stale Active service
        // indistinguishable from a healthy Idle one
        Assert.Equal(StateCategory.Active, row.Category);
    }

    // ---- §3.3 modes -----------------------------------------------------------

    [Theory]
    [InlineData("Operator", "Oper", true)]
    [InlineData("Automatic", "Auto", false)]
    [InlineData("Off", "Off", false)]
    [InlineData(null, "—", false)]
    public void The_operation_badge_shows_the_active_mode_and_accents_only_Operator(
        string? active, string expectedLabel, bool expectedAccent)
    {
        var row = ServiceRowProjection.Project(Service(), Snapshot(operationMode: active));
        Assert.Equal(expectedLabel, row.Operation.Label);
        Assert.Equal(expectedAccent, row.Operation.IsAccented);
    }

    [Theory]
    [InlineData("Int", "Int")]
    [InlineData("Ext", "Ext")]
    [InlineData(null, "—")]
    public void The_source_badge_shows_the_active_mode_and_is_never_accented(
        string? active, string expectedLabel)
    {
        var row = ServiceRowProjection.Project(Service(), Snapshot(sourceMode: active));
        Assert.Equal(expectedLabel, row.Source.Label);
        Assert.False(row.Source.IsAccented);
    }

    // ---- §3.5 pending procedure ----------------------------------------------

    [Fact]
    public void No_procedure_reading_renders_an_em_dash()
    {
        var row = ServiceRowProjection.Project(Service(), Snapshot());
        Assert.Equal("—", row.CurrentProcedureText);
        Assert.Equal(string.Empty, row.RequestedProcedureText);
        Assert.False(row.HasPendingProcedure);
    }

    [Fact]
    public void A_settled_procedure_shows_only_its_name()
    {
        var row = ServiceRowProjection.Project(
            Service(("Dosis A", 1), ("Dosis B", 2)),
            Snapshot(currentProcedure: 1, requestedProcedure: 1));

        Assert.Equal("Dosis A", row.CurrentProcedureText);
        Assert.Equal(string.Empty, row.RequestedProcedureText);
        Assert.False(row.HasPendingProcedure);
    }

    /// <summary>The requested half carries the arrow, so the two halves can be rendered as two
    /// runs in different palettes without the view deciding where the arrow belongs.</summary>
    [Fact]
    public void A_pending_change_splits_current_from_the_arrow_and_the_requested_name()
    {
        var row = ServiceRowProjection.Project(
            Service(("Dosis A", 1), ("Dosis B", 2)),
            Snapshot(currentProcedure: 1, requestedProcedure: 2));

        Assert.Equal("Dosis A", row.CurrentProcedureText);
        Assert.Equal("→ Dosis B", row.RequestedProcedureText);
        Assert.True(row.HasPendingProcedure);
    }

    /// <summary>Concatenating the two halves must still read as one sentence — the split is a
    /// palette boundary, not a change of wording.</summary>
    [Fact]
    public void The_two_halves_joined_read_as_the_whole_pending_reading()
    {
        var row = ServiceRowProjection.Project(
            Service(("Dosis A", 1), ("Dosis B", 2)),
            Snapshot(currentProcedure: 1, requestedProcedure: 2));

        Assert.Equal("Dosis A → Dosis B",
            $"{row.CurrentProcedureText} {row.RequestedProcedureText}");
    }

    /// <summary>A settled reading must leave the pending run empty, not whitespace or a bare
    /// arrow: the row renders it unconditionally and an empty run contributes nothing.</summary>
    [Fact]
    public void A_settled_reading_leaves_no_dangling_arrow()
    {
        var row = ServiceRowProjection.Project(
            Service(("Dosis A", 1)), Snapshot(currentProcedure: 1));

        Assert.Equal(string.Empty, row.RequestedProcedureText);
        Assert.DoesNotContain("→", row.CurrentProcedureText);
    }

    [Fact]
    public void An_unresolvable_requested_id_renders_as_the_bare_number()
    {
        var row = ServiceRowProjection.Project(
            Service(("Dosis A", 1)),
            Snapshot(currentProcedure: 1, requestedProcedure: 99));

        Assert.Equal("Dosis A", row.CurrentProcedureText);
        Assert.Equal("→ 99", row.RequestedProcedureText);
        Assert.True(row.HasPendingProcedure);
    }

    [Fact]
    public void An_unresolvable_current_id_renders_as_the_bare_number()
    {
        var row = ServiceRowProjection.Project(
            Service(("Dosis A", 1)), Snapshot(currentProcedure: 42));

        Assert.Equal("42", row.CurrentProcedureText);
        Assert.Equal(string.Empty, row.RequestedProcedureText);
    }

    [Fact]
    public void A_current_id_of_zero_renders_as_Unset()
    {
        var row = ServiceRowProjection.Project(
            Service(("Dosis A", 1)), Snapshot(currentProcedure: 0));

        Assert.Equal("Unset", row.CurrentProcedureText);
    }

    [Fact]
    public void A_requested_id_of_zero_renders_as_Unset()
    {
        var row = ServiceRowProjection.Project(
            Service(("Dosis A", 1)), Snapshot(currentProcedure: 1, requestedProcedure: 0));

        Assert.Equal("→ Unset", row.RequestedProcedureText);
    }

    /// <summary>Requested-but-no-current is still pending: the em dash is the current half.</summary>
    [Fact]
    public void A_requested_procedure_with_no_current_reading_is_pending()
    {
        var row = ServiceRowProjection.Project(
            Service(("Dosis A", 1), ("Dosis B", 2)),
            Snapshot(requestedProcedure: 2));

        Assert.Equal("—", row.CurrentProcedureText);
        Assert.Equal("→ Dosis B", row.RequestedProcedureText);
        Assert.True(row.HasPendingProcedure);
    }

    // ---- §3.4 channel access --------------------------------------------------

    [Fact]
    public void A_channel_that_was_never_read_is_NotRead_rather_than_Unknown()
    {
        // absence of a reading is not a fault and must not wear the error palette
        Assert.Equal(ChannelAccess.NotRead, ServiceRowProjection.AccessOf(null));
    }

    [Theory]
    [InlineData(0u, ChannelAccess.Yours)]
    [InlineData(1u, ChannelAccess.Automation)]
    [InlineData(7u, ChannelAccess.Unknown)]
    public void A_channel_reading_maps_to_its_access(uint raw, ChannelAccess expected) =>
        Assert.Equal(expected, ServiceRowProjection.AccessOf(ChannelInfo.From(raw)));
}
