using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class ServiceStateModelTests
{
    [Theory]
    [InlineData(ServiceCommand.Reset, 2u)]
    [InlineData(ServiceCommand.Start, 4u)]
    [InlineData(ServiceCommand.Stop, 8u)]
    [InlineData(ServiceCommand.Hold, 16u)]
    [InlineData(ServiceCommand.Unhold, 32u)]
    [InlineData(ServiceCommand.Pause, 64u)]
    [InlineData(ServiceCommand.Resume, 128u)]
    [InlineData(ServiceCommand.Abort, 256u)]
    [InlineData(ServiceCommand.Restart, 512u)]
    [InlineData(ServiceCommand.Complete, 1024u)]
    public void Command_bit_values_match_VDI_2658_4(ServiceCommand command, uint expected)
        => Assert.Equal(expected, (uint)command);

    [Theory]
    [InlineData(ServiceStateValue.Stopped, 4u)]
    [InlineData(ServiceStateValue.Starting, 8u)]
    [InlineData(ServiceStateValue.Idle, 16u)]
    [InlineData(ServiceStateValue.Paused, 32u)]
    [InlineData(ServiceStateValue.Execute, 64u)]
    [InlineData(ServiceStateValue.Stopping, 128u)]
    [InlineData(ServiceStateValue.Aborting, 256u)]
    [InlineData(ServiceStateValue.Aborted, 512u)]
    [InlineData(ServiceStateValue.Holding, 1024u)]
    [InlineData(ServiceStateValue.Held, 2048u)]
    [InlineData(ServiceStateValue.Unholding, 4096u)]
    [InlineData(ServiceStateValue.Pausing, 8192u)]
    [InlineData(ServiceStateValue.Resuming, 16384u)]
    [InlineData(ServiceStateValue.Resetting, 32768u)]
    [InlineData(ServiceStateValue.Completing, 65536u)]
    [InlineData(ServiceStateValue.Completed, 131072u)]
    public void State_bit_values_match_VDI_2658_4(ServiceStateValue state, uint expected)
        => Assert.Equal(expected, (uint)state);

    [Theory]
    [InlineData(16u, StateCategory.Idle)]        // Idle
    [InlineData(131072u, StateCategory.Idle)]    // Completed
    [InlineData(64u, StateCategory.Active)]      // Execute
    [InlineData(8u, StateCategory.Active)]       // Starting
    [InlineData(32u, StateCategory.PausedOrHeld)]   // Paused
    [InlineData(2048u, StateCategory.PausedOrHeld)] // Held
    [InlineData(256u, StateCategory.Error)]      // Aborting
    [InlineData(512u, StateCategory.Error)]      // Aborted
    [InlineData(4u, StateCategory.Error)]        // Stopped — mirrors Aborted, not a clean Idle rest
    [InlineData(128u, StateCategory.Error)]      // Stopping — mirrors Aborting
    [InlineData(8192u, StateCategory.PausedOrHeld)] // Pausing — mirrors Paused
    [InlineData(1024u, StateCategory.PausedOrHeld)] // Holding — mirrors Held
    public void States_map_to_their_category(uint raw, StateCategory expected)
        => Assert.Equal(expected, ServiceStateInfo.From(raw).Category);

    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(3u)]
    [InlineData(999999u)]
    public void Undefined_bit_patterns_are_Unknown_and_never_throw(uint raw)
    {
        var info = ServiceStateInfo.From(raw);

        Assert.Equal(StateCategory.Unknown, info.Category);
        Assert.False(string.IsNullOrWhiteSpace(info.DisplayName));
    }

    [Fact]
    public void CommandEn_bitmask_permits_exactly_the_bits_it_sets()
    {
        // A service in Idle typically permits Start and Stop only.
        var permissions = CommandPermissions.From((uint)(ServiceCommand.Start | ServiceCommand.Stop));

        Assert.True(permissions.Permits(ServiceCommand.Start));
        Assert.True(permissions.Permits(ServiceCommand.Stop));
        Assert.False(permissions.Permits(ServiceCommand.Abort));
        Assert.False(permissions.Permits(ServiceCommand.Reset));
    }

    [Fact]
    public void An_empty_CommandEn_permits_nothing()
    {
        var permissions = CommandPermissions.From(0);

        foreach (var command in ServiceCommands.OperatorWritable)
        {
            Assert.False(permissions.Permits(command));
        }
    }

    [Fact]
    public void Exactly_ten_commands_are_operator_writable()
    {
        // The intermediate states (Starting, Stopping, Holding, ...) transition automatically and
        // must never be offered as buttons — see the spec's §7.3.
        Assert.Equal(10, ServiceCommands.OperatorWritable.Count);
        Assert.DoesNotContain(ServiceCommand.None, ServiceCommands.OperatorWritable);
    }
}
