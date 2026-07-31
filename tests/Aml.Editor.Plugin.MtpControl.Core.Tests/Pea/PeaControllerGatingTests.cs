using Xunit;
using Opc.Ua;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerGatingTests
{
    private static async Task<(PeaController Controller, FakePeaConnection Fake, string ServiceRefId)> Connected()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.Bohrmodul());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);
        return (controller, fake, service.RefId);
    }

    private static void MakeOperatorAndPermitStart(PeaController controller, FakePeaConnection fake, string refId)
    {
        var service = controller.Model!.Services.Single(s => s.RefId == refId);
        fake.Push(service.Nodes["StateOffAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateOpAct"], new DataValue(new Variant(true)));
        fake.Push(service.Nodes["StateAutAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["CommandEn"], new DataValue(new Variant((uint)ServiceCommand.Start)));
    }

    [Fact]
    public async Task Disarmed_cannot_issue_a_command_even_when_the_PEA_permits_it()
    {
        var (controller, fake, refId) = await Connected();
        MakeOperatorAndPermitStart(controller, fake, refId);

        Assert.False(controller.CanIssueCommand(refId, ServiceCommand.Start));
    }

    [Fact]
    public async Task Armed_but_CommandEn_denies_cannot_issue()
    {
        var (controller, fake, refId) = await Connected();
        MakeOperatorAndPermitStart(controller, fake, refId); // permits Start only
        controller.Arm();

        Assert.False(controller.CanIssueCommand(refId, ServiceCommand.Stop));
    }

    [Fact]
    public async Task Armed_and_permitted_but_not_Operator_mode_cannot_issue()
    {
        var (controller, fake, refId) = await Connected();
        var service = controller.Model!.Services.Single(s => s.RefId == refId);
        fake.Push(service.Nodes["StateOffAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateOpAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateAutAct"], new DataValue(new Variant(true))); // Automatic
        fake.Push(service.Nodes["CommandEn"], new DataValue(new Variant((uint)ServiceCommand.Start)));
        controller.Arm();

        Assert.False(controller.CanIssueCommand(refId, ServiceCommand.Start));
    }

    [Fact]
    public async Task Armed_permitted_and_Operator_mode_can_issue()
    {
        var (controller, fake, refId) = await Connected();
        MakeOperatorAndPermitStart(controller, fake, refId);
        controller.Arm();

        Assert.True(controller.CanIssueCommand(refId, ServiceCommand.Start));
    }

    [Fact]
    public async Task Stale_data_blocks_a_command_even_when_otherwise_permitted()
    {
        var clock = new ManualTimeProvider();
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake, timeProvider: clock);
        controller.LoadDocument(FixtureLoader.Bohrmodul());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);
        MakeOperatorAndPermitStart(controller, fake, service.RefId);
        controller.Arm();
        clock.UtcNow += PeaController.StalenessWindow + TimeSpan.FromSeconds(1);

        Assert.False(controller.CanIssueCommand(service.RefId, ServiceCommand.Start));
    }

    [Fact]
    public async Task Procedure_writes_need_Operator_mode_but_no_CommandEn()
    {
        var (controller, fake, refId) = await Connected();
        var service = controller.Model!.Services.Single(s => s.RefId == refId);
        fake.Push(service.Nodes["StateOffAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateOpAct"], new DataValue(new Variant(true)));
        fake.Push(service.Nodes["StateAutAct"], new DataValue(new Variant(false)));
        controller.Arm();

        Assert.True(controller.CanWriteProcedure(refId));
    }

    [Fact]
    public async Task Procedure_writes_are_blocked_outside_Operator_mode()
    {
        var (controller, _, refId) = await Connected();
        controller.Arm(); // no *Act values pushed at all -> Active is null, not "Operator"

        Assert.False(controller.CanWriteProcedure(refId));
    }

    [Fact]
    public async Task Mode_writes_need_only_arming_not_Operator_mode()
    {
        var (controller, fake, refId) = await Connected();
        var service = controller.Model!.Services.Single(s => s.RefId == refId);
        fake.Push(service.Nodes["StateOffAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateOpAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateAutAct"], new DataValue(new Variant(true))); // Automatic
        controller.Arm();

        Assert.True(controller.CanWriteMode(refId));
    }

    [Fact]
    public async Task Mode_writes_are_blocked_while_disarmed()
    {
        var (controller, _, refId) = await Connected();

        Assert.False(controller.CanWriteMode(refId));
    }
}
