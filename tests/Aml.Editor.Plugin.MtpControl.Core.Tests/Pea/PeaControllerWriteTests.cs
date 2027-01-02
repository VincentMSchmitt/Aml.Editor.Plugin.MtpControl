using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;
using Opc.Ua;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerWriteTests
{
    private static async Task<(PeaController Controller, FakePeaConnection Fake, string ServiceRefId)> ArmedAndOperator()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);
        fake.Push(service.Nodes["StateOffAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateOpAct"], new DataValue(new Variant(true)));
        fake.Push(service.Nodes["StateAutAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["CommandEn"], new DataValue(new Variant((uint)ServiceCommand.Start)));
        controller.Arm();
        return (controller, fake, service.RefId);
    }

    private static NodeRef Node(PeaController controller, string serviceRefId, string variable) =>
        controller.Model!.Services.Single(s => s.RefId == serviceRefId).Nodes[variable];

    [Fact]
    public async Task WriteCommandAsync_writes_the_command_bit_value()
    {
        var (controller, fake, refId) = await ArmedAndOperator();

        await controller.WriteCommandAsync(refId, ServiceCommand.Start, CancellationToken.None);

        var write = Assert.Single(fake.Writes);
        Assert.Equal(Node(controller, refId, "CommandOp"), write.Node);
        Assert.Equal((uint)ServiceCommand.Start, write.Value);
    }

    [Fact]
    public async Task WriteCommandAsync_throws_and_writes_nothing_when_not_permitted()
    {
        var (controller, fake, refId) = await ArmedAndOperator();

        await Assert.ThrowsAsync<CommandNotPermittedException>(() =>
            controller.WriteCommandAsync(refId, ServiceCommand.Abort, CancellationToken.None));

        Assert.Empty(fake.Writes);
    }

    [Fact]
    public async Task WriteProcedureAsync_writes_the_requested_id()
    {
        var (controller, fake, refId) = await ArmedAndOperator();

        await controller.WriteProcedureAsync(refId, 2, CancellationToken.None);

        var write = Assert.Single(fake.Writes);
        Assert.Equal(Node(controller, refId, "ProcedureOp"), write.Node);
        // ProcedureOp is UInt32 on the wire (same family as CommandOp) — an Int32 write gets
        // BadTypeMismatch back from a real server.
        Assert.Equal((uint)2, write.Value);
    }

    [Theory]
    [InlineData(OperationModeTarget.Off, "StateOffOp")]
    [InlineData(OperationModeTarget.Operator, "StateOpOp")]
    [InlineData(OperationModeTarget.Automatic, "StateAutOp")]
    public async Task WriteOperationModeAsync_writes_true_to_the_target_flag(OperationModeTarget target, string variable)
    {
        var (controller, fake, refId) = await ArmedAndOperator();

        await controller.WriteOperationModeAsync(refId, target, CancellationToken.None);

        var write = Assert.Single(fake.Writes);
        Assert.Equal(Node(controller, refId, variable), write.Node);
        Assert.Equal(true, write.Value);
    }

    [Fact]
    public async Task WriteOperationModeAsync_succeeds_even_while_already_in_Automatic()
    {
        // Proves the design-doc §2.2 correction: mode writes aren't gated on the current mode.
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);
        fake.Push(service.Nodes["StateOffAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateOpAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateAutAct"], new DataValue(new Variant(true)));
        controller.Arm();

        await controller.WriteOperationModeAsync(service.RefId, OperationModeTarget.Operator, CancellationToken.None);

        var write = Assert.Single(fake.Writes);
        Assert.Equal(service.Nodes["StateOpOp"], write.Node);
    }

    [Theory]
    [InlineData(SourceModeTarget.Internal, "SrcIntOp")]
    [InlineData(SourceModeTarget.External, "SrcExtOp")]
    public async Task WriteSourceModeAsync_writes_true_to_the_target_flag(SourceModeTarget target, string variable)
    {
        var (controller, fake, refId) = await ArmedAndOperator();

        await controller.WriteSourceModeAsync(refId, target, CancellationToken.None);

        var write = Assert.Single(fake.Writes);
        Assert.Equal(Node(controller, refId, variable), write.Node);
        Assert.Equal(true, write.Value);
    }

    [Fact]
    public async Task Any_write_while_disarmed_throws_and_writes_nothing()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        await Assert.ThrowsAsync<CommandNotPermittedException>(() =>
            controller.WriteOperationModeAsync(service.RefId, OperationModeTarget.Operator, CancellationToken.None));

        Assert.Empty(fake.Writes);
    }
}
