using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.ServiceState;

/// <summary>Spec §4.4 (Monitor) and §4.5 (Control).</summary>
public class StateMachineProjectionTests
{
    private static CommandPermissions All() => CommandPermissions.From(uint.MaxValue);
    private static CommandPermissions None() => CommandPermissions.From(0);

    /// <summary>The only operation mode under which PeaController.CanIssueCommand says yes.</summary>
    private const string Operator = StateMachineProjection.OperatorMode;

    private static StateBox Box(IReadOnlyList<StateBox> boxes, ServiceStateValue state) =>
        boxes.Single(b => b.State == state);

    [Fact]
    public void Projection_always_returns_all_sixteen_states_in_a_stable_order()
    {
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: All(), operationMode: Operator);
        Assert.Equal(ServiceStateMachine.AllStates, boxes.Select(b => b.State));
    }

    // ---- Monitor: §4.4 --------------------------------------------------------

    [Fact]
    public void Monitor_shows_state_names_and_nothing_is_clickable()
    {
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: false,
                                                   stale: false, permissions: All(), operationMode: Operator);

        Assert.Equal(StateBoxKind.Active, Box(boxes, ServiceStateValue.Execute).Kind);
        Assert.All(boxes.Where(b => b.State != ServiceStateValue.Execute),
                   b => Assert.Equal(StateBoxKind.StateName, b.Kind));
        Assert.DoesNotContain(boxes, b => b.IsClickable);
        Assert.Equal("HOLDING", Box(boxes, ServiceStateValue.Holding).Label);
    }

    [Fact]
    public void Monitor_gives_no_preview_of_what_arming_would_unlock()
    {
        var monitor = StateMachineProjection.Project(ServiceStateValue.Execute, armed: false,
                                                     stale: false, permissions: All(), operationMode: Operator);
        Assert.DoesNotContain(monitor, b => b.Command != ServiceCommand.None);
        Assert.DoesNotContain(monitor, b => b.IsRestingDestination);
    }

    // ---- Control: §4.5 --------------------------------------------------------

    [Fact]
    public void Control_from_Execute_turns_the_six_reachable_boxes_into_commands()
    {
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: All(), operationMode: Operator);

        Assert.Equal("Restart",  Box(boxes, ServiceStateValue.Starting).Label);
        Assert.Equal("Pause",    Box(boxes, ServiceStateValue.Pausing).Label);
        Assert.Equal("Complete", Box(boxes, ServiceStateValue.Completing).Label);
        Assert.Equal("Hold",     Box(boxes, ServiceStateValue.Holding).Label);
        Assert.Equal("Stop",     Box(boxes, ServiceStateValue.Stopping).Label);
        Assert.Equal("Abort",    Box(boxes, ServiceStateValue.Aborting).Label);

        Assert.Equal(6, boxes.Count(b => b.IsClickable));
        // unreachable boxes keep their own name
        Assert.Equal("COMPLETED", Box(boxes, ServiceStateValue.Completed).Label);
        Assert.Equal(StateBoxKind.StateNameUnreachable, Box(boxes, ServiceStateValue.Completed).Kind);
    }

    [Fact]
    public void An_unreachable_state_name_is_a_different_kind_under_Control_than_under_Monitor()
    {
        // The view cannot mute one and not the other unless Core separates them: §4.4's neutral
        // Monitor palette and §4.5's muted unreachable box are two renderings of "COMPLETED".
        var monitor = StateMachineProjection.Project(ServiceStateValue.Execute, armed: false,
                                                     stale: false, permissions: All(),
                                                     operationMode: Operator);
        var control = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                     stale: false, permissions: All(),
                                                     operationMode: Operator);

        Assert.Equal(StateBoxKind.StateName, Box(monitor, ServiceStateValue.Completed).Kind);
        Assert.Equal(StateBoxKind.StateNameUnreachable, Box(control, ServiceStateValue.Completed).Kind);
        Assert.Equal(Box(monitor, ServiceStateValue.Completed).Label,
                     Box(control, ServiceStateValue.Completed).Label);
        // and Monitor never produces the Control-only kind
        Assert.DoesNotContain(monitor, b => b.Kind == StateBoxKind.StateNameUnreachable);
    }

    // ---- operation mode: PeaController.CanIssueCommand's third condition ------

    [Fact]
    public void Automatic_mode_yields_no_clickable_boxes_even_with_a_permissive_CommandEn()
    {
        // The failure this guards: Execute + armed + CommandEn permits Abort, so the box rendered
        // live, the operator confirmed the disruptive-command dialog, and WriteCommandAsync threw
        // CommandNotPermittedException into a banner. A confirmed abort that did nothing is worse
        // than one never offered.
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: All(),
                                                   operationMode: "Automatic");

        Assert.DoesNotContain(boxes, b => b.IsClickable);
        Assert.DoesNotContain(boxes, b => b.IsRestingDestination);
    }

    [Fact]
    public void Automatic_mode_still_shows_the_in_scope_commands_as_refused_rather_than_as_names()
    {
        // Not the Monitor rendering: §4.5's "Complete applies here and the PEA is refusing it" is
        // the useful reading, and CommandRefused is the kind that carries the "switch to Operator"
        // tooltip from DescribeDisabledReason.
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: All(),
                                                   operationMode: "Automatic");

        var abort = Box(boxes, ServiceStateValue.Aborting);
        Assert.Equal(StateBoxKind.CommandRefused, abort.Kind);
        Assert.Equal("Abort", abort.Label);
        Assert.Equal(ServiceCommand.Abort, abort.Command);
        Assert.Equal(6, boxes.Count(b => b.Kind == StateBoxKind.CommandRefused));
    }

    [Theory]
    [InlineData("Automatic")]
    [InlineData("Off")]
    [InlineData(null)]
    [InlineData("operator")]   // the controller's comparison is ordinal and case-sensitive
    public void Any_operation_mode_but_Operator_refuses_every_command(string? mode)
    {
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: All(),
                                                   operationMode: mode);
        Assert.DoesNotContain(boxes, b => b.IsClickable);
    }

    [Fact]
    public void Operator_mode_is_unaffected_by_the_new_check()
    {
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: All(),
                                                   operationMode: Operator);
        Assert.Equal(6, boxes.Count(b => b.IsClickable));
    }

    [Fact]
    public void Monitor_looks_the_same_whatever_the_operation_mode_says()
    {
        // Mode only gates commands, and Monitor offers none — so it must not leak into §4.4's
        // rendering, which would make the read-only view flicker on a mode change.
        var inOperator = StateMachineProjection.Project(ServiceStateValue.Execute, armed: false,
                                                        stale: false, permissions: All(),
                                                        operationMode: Operator);
        var inAutomatic = StateMachineProjection.Project(ServiceStateValue.Execute, armed: false,
                                                         stale: false, permissions: All(),
                                                         operationMode: "Automatic");
        Assert.Equal(inOperator, inAutomatic);
    }

    [Fact]
    public void Hold_Stop_and_Abort_are_marked_disruptive_and_the_rest_are_not()
    {
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: All(), operationMode: Operator);

        Assert.Equal(StateBoxKind.CommandDisruptive, Box(boxes, ServiceStateValue.Holding).Kind);
        Assert.Equal(StateBoxKind.CommandDisruptive, Box(boxes, ServiceStateValue.Stopping).Kind);
        Assert.Equal(StateBoxKind.CommandDisruptive, Box(boxes, ServiceStateValue.Aborting).Kind);
        Assert.Equal(StateBoxKind.Command, Box(boxes, ServiceStateValue.Pausing).Kind);
        Assert.Equal(StateBoxKind.Command, Box(boxes, ServiceStateValue.Starting).Kind);
        Assert.Equal(StateBoxKind.Command, Box(boxes, ServiceStateValue.Completing).Kind);
    }

    [Fact]
    public void A_command_refused_by_CommandEn_keeps_its_word_but_is_not_clickable()
    {
        // everything except Complete
        var permissions = CommandPermissions.From(uint.MaxValue & ~(uint)ServiceCommand.Complete);
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: permissions, operationMode: Operator);

        var completing = Box(boxes, ServiceStateValue.Completing);
        Assert.Equal(StateBoxKind.CommandRefused, completing.Kind);
        Assert.Equal("Complete", completing.Label);
        Assert.False(completing.IsClickable);
        Assert.True(Box(boxes, ServiceStateValue.Holding).IsClickable);
    }

    [Fact]
    public void Starting_reads_Start_from_Idle_and_Restart_from_Execute()
    {
        var fromIdle = StateMachineProjection.Project(ServiceStateValue.Idle, armed: true,
                                                      stale: false, permissions: All(), operationMode: Operator);
        var fromExecute = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                         stale: false, permissions: All(), operationMode: Operator);

        Assert.Equal("Start",   Box(fromIdle, ServiceStateValue.Starting).Label);
        Assert.Equal("Restart", Box(fromExecute, ServiceStateValue.Starting).Label);
    }

    [Fact]
    public void Resting_destinations_are_marked_for_enabled_commands_only()
    {
        // Abort refused, everything else allowed
        var permissions = CommandPermissions.From(uint.MaxValue & ~(uint)ServiceCommand.Abort);
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: permissions, operationMode: Operator);

        Assert.True(Box(boxes, ServiceStateValue.Held).IsRestingDestination);    // via Hold
        Assert.True(Box(boxes, ServiceStateValue.Paused).IsRestingDestination);  // via Pause
        Assert.True(Box(boxes, ServiceStateValue.Stopped).IsRestingDestination); // via Stop
        Assert.False(Box(boxes, ServiceStateValue.Aborted).IsRestingDestination); // Abort refused
    }

    [Fact]
    public void A_resting_destination_is_still_an_unreachable_state_name()
    {
        // MarkRestingDestinations has to look for the Control-mode kind now. If it kept looking for
        // StateName it would silently mark nothing, and the dotted outline would vanish again.
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: All(),
                                                   operationMode: Operator);

        var held = Box(boxes, ServiceStateValue.Held);
        Assert.True(held.IsRestingDestination);
        Assert.Equal(StateBoxKind.StateNameUnreachable, held.Kind);
        Assert.Equal("HELD", held.Label);
        Assert.All(boxes.Where(b => b.IsRestingDestination),
                   b => Assert.Equal(StateBoxKind.StateNameUnreachable, b.Kind));
    }

    // ---- staleness and unknown state ------------------------------------------

    [Fact]
    public void A_stale_service_renders_exactly_like_Monitor_even_while_armed()
    {
        var stale = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: true, permissions: All(), operationMode: Operator);
        var monitor = StateMachineProjection.Project(ServiceStateValue.Execute, armed: false,
                                                     stale: false, permissions: All(), operationMode: Operator);
        Assert.Equal(monitor, stale);
    }

    [Fact]
    public void A_null_active_state_leaves_every_box_a_plain_state_name()
    {
        var boxes = StateMachineProjection.Project(active: null, armed: true,
                                                   stale: false, permissions: All(), operationMode: Operator);
        Assert.All(boxes, b => Assert.Equal(StateBoxKind.StateName, b.Kind));
        Assert.DoesNotContain(boxes, b => b.IsClickable);
    }

    [Fact]
    public void Null_permissions_refuse_everything_rather_than_permitting_it()
    {
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: null, operationMode: Operator);
        Assert.DoesNotContain(boxes, b => b.IsClickable);
        Assert.Equal(StateBoxKind.CommandRefused, Box(boxes, ServiceStateValue.Holding).Kind);
    }

    [Fact]
    public void An_empty_CommandEn_mask_refuses_every_command_in_scope()
    {
        var boxes = StateMachineProjection.Project(ServiceStateValue.Execute, armed: true,
                                                   stale: false, permissions: None(), operationMode: Operator);
        Assert.Equal(6, boxes.Count(b => b.Kind == StateBoxKind.CommandRefused));
        Assert.DoesNotContain(boxes, b => b.IsClickable);
    }
}
