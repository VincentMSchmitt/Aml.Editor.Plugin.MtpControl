using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.ServiceState;

/// <summary>
/// The tables in <see cref="ServiceStateMachine"/> come from VDI/VDE/NAMUR 2658 Blatt 4, figure 3
/// (p. 12). They decide what an operator is offered, so they are asserted exhaustively rather than
/// by sampling: every command against every state.
/// </summary>
public class ServiceStateMachineTests
{
    [Fact]
    public void AllStates_is_the_sixteen_real_states_without_Undefined()
    {
        Assert.Equal(16, ServiceStateMachine.AllStates.Count);
        Assert.DoesNotContain(ServiceStateValue.Undefined, ServiceStateMachine.AllStates);
        Assert.Equal(ServiceStateMachine.AllStates.Count,
                     ServiceStateMachine.AllStates.Distinct().Count());
    }

    [Theory]
    [InlineData(ServiceStateValue.Starting)]
    [InlineData(ServiceStateValue.Stopping)]
    [InlineData(ServiceStateValue.Holding)]
    [InlineData(ServiceStateValue.Pausing)]
    [InlineData(ServiceStateValue.Resuming)]
    [InlineData(ServiceStateValue.Unholding)]
    [InlineData(ServiceStateValue.Resetting)]
    [InlineData(ServiceStateValue.Completing)]
    [InlineData(ServiceStateValue.Aborting)]
    public void Transient_states_are_the_nine_that_resolve_themselves(ServiceStateValue state) =>
        Assert.True(ServiceStateMachine.IsTransient(state));

    [Theory]
    [InlineData(ServiceStateValue.Idle)]
    [InlineData(ServiceStateValue.Execute)]
    [InlineData(ServiceStateValue.Paused)]
    [InlineData(ServiceStateValue.Held)]
    [InlineData(ServiceStateValue.Stopped)]
    [InlineData(ServiceStateValue.Aborted)]
    [InlineData(ServiceStateValue.Completed)]
    public void Non_transient_states_wait_for_an_operator(ServiceStateValue state) =>
        Assert.False(ServiceStateMachine.IsTransient(state));

    [Fact]
    public void Every_command_has_exactly_one_target_state()
    {
        var expected = new Dictionary<ServiceCommand, ServiceStateValue>
        {
            [ServiceCommand.Start]    = ServiceStateValue.Starting,
            [ServiceCommand.Restart]  = ServiceStateValue.Starting,
            [ServiceCommand.Pause]    = ServiceStateValue.Pausing,
            [ServiceCommand.Resume]   = ServiceStateValue.Resuming,
            [ServiceCommand.Hold]     = ServiceStateValue.Holding,
            [ServiceCommand.Unhold]   = ServiceStateValue.Unholding,
            [ServiceCommand.Stop]     = ServiceStateValue.Stopping,
            [ServiceCommand.Abort]    = ServiceStateValue.Aborting,
            [ServiceCommand.Complete] = ServiceStateValue.Completing,
            [ServiceCommand.Reset]    = ServiceStateValue.Resetting,
        };
        foreach (var (command, target) in expected)
            Assert.Equal(target, ServiceStateMachine.TargetOf(command));
    }

    [Fact]
    public void Every_transient_state_settles_into_a_non_transient_one()
    {
        var expected = new Dictionary<ServiceStateValue, ServiceStateValue>
        {
            [ServiceStateValue.Starting]   = ServiceStateValue.Execute,
            [ServiceStateValue.Completing] = ServiceStateValue.Completed,
            [ServiceStateValue.Pausing]    = ServiceStateValue.Paused,
            [ServiceStateValue.Resuming]   = ServiceStateValue.Execute,
            [ServiceStateValue.Holding]    = ServiceStateValue.Held,
            [ServiceStateValue.Unholding]  = ServiceStateValue.Execute,
            [ServiceStateValue.Stopping]   = ServiceStateValue.Stopped,
            [ServiceStateValue.Aborting]   = ServiceStateValue.Aborted,
            [ServiceStateValue.Resetting]  = ServiceStateValue.Idle,
        };
        foreach (var (transient, resting) in expected)
        {
            var resolved = ServiceStateMachine.RestingAfter(transient);
            Assert.Equal(resting, resolved);
            Assert.False(ServiceStateMachine.IsTransient(resolved));
        }
    }

    // ---- the layer table, spec §4.2(b) ----------------------------------------

    private static readonly ServiceStateValue[] Layer1 =
    [
        ServiceStateValue.Execute, ServiceStateValue.Pausing,
        ServiceStateValue.Paused,  ServiceStateValue.Resuming,
    ];
    private static readonly ServiceStateValue[] Layer2 =
    [
        .. Layer1,
        ServiceStateValue.Starting, ServiceStateValue.Completing, ServiceStateValue.Unholding,
    ];
    private static readonly ServiceStateValue[] Layer3 =
        [.. Layer2, ServiceStateValue.Holding, ServiceStateValue.Held];
    private static readonly ServiceStateValue[] Layer4 =
        [.. Layer3, ServiceStateValue.Stopping, ServiceStateValue.Stopped];

    public static TheoryData<ServiceCommand, ServiceStateValue[]> ScopeTable() => new()
    {
        { ServiceCommand.Complete, Layer1 },
        { ServiceCommand.Hold,     Layer2 },
        { ServiceCommand.Stop,     Layer3 },
        { ServiceCommand.Abort,    Layer4 },
        { ServiceCommand.Start,    [ServiceStateValue.Idle] },
        { ServiceCommand.Restart,  [ServiceStateValue.Execute] },
        { ServiceCommand.Pause,    [ServiceStateValue.Execute] },
        { ServiceCommand.Resume,   [ServiceStateValue.Paused] },
        { ServiceCommand.Unhold,   [ServiceStateValue.Held] },
        { ServiceCommand.Reset,    [ServiceStateValue.Completed, ServiceStateValue.Stopped,
                                    ServiceStateValue.Aborted] },
    };

    /// <summary>160 assertions from one table — the cheapest guard on the riskiest data.</summary>
    [Theory]
    [MemberData(nameof(ScopeTable))]
    public void IsInScope_matches_figure_3_for_every_state(
        ServiceCommand command, ServiceStateValue[] issuableFrom)
    {
        foreach (var state in ServiceStateMachine.AllStates)
        {
            var expected = issuableFrom.Contains(state);
            Assert.Equal(expected, ServiceStateMachine.IsInScope(command, state));
        }
        Assert.Equal(issuableFrom.OrderBy(v => v),
                     ServiceStateMachine.IssuableFrom(command).OrderBy(v => v));
    }

    /// <summary>
    /// Layer 2 is not a rectangle in figure 3: it steps down to take in Unholding while leaving
    /// Held and Holding in layer 3. Any implementation that treats the layers as an ordered range
    /// gets exactly this wrong, so it is asserted on its own.
    /// </summary>
    [Fact]
    public void Hold_reaches_Unholding_but_not_Held_or_Holding()
    {
        Assert.True(ServiceStateMachine.IsInScope(ServiceCommand.Hold, ServiceStateValue.Unholding));
        Assert.False(ServiceStateMachine.IsInScope(ServiceCommand.Hold, ServiceStateValue.Held));
        Assert.False(ServiceStateMachine.IsInScope(ServiceCommand.Hold, ServiceStateValue.Holding));
    }

    [Fact]
    public void No_command_is_in_scope_from_Undefined()
    {
        foreach (var command in ServiceCommands.OperatorWritable)
            Assert.False(ServiceStateMachine.IsInScope(command, ServiceStateValue.Undefined));
    }
}
