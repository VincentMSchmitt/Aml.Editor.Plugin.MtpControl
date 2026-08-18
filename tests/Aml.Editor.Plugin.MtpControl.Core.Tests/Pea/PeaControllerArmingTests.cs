using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerArmingTests
{
    private static async Task<(PeaController Controller, FakePeaConnection Fake)> Connected()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);
        return (controller, fake);
    }

    [Fact]
    public void Starts_in_Monitor_by_default()
    {
        var controller = new PeaController();
        Assert.Equal(ArmedState.Monitor, controller.Armed);
    }

    [Fact]
    public void Can_seed_an_initial_armed_state()
    {
        var controller = new PeaController(initialArmedState: ArmedState.Control);
        Assert.Equal(ArmedState.Control, controller.Armed);
    }

    [Fact]
    public async Task Arming_while_connected_succeeds()
    {
        var (controller, _) = await Connected();

        controller.Arm();

        Assert.Equal(ArmedState.Control, controller.Armed);
    }

    [Fact]
    public void Arming_without_a_connection_throws()
    {
        var controller = new PeaController();
        Assert.Throws<InvalidOperationException>(() => controller.Arm());
    }

    [Fact]
    public async Task Disconnecting_drops_back_to_Monitor()
    {
        var (controller, _) = await Connected();
        controller.Arm();

        await controller.DisconnectAsync(CancellationToken.None);

        Assert.Equal(ArmedState.Monitor, controller.Armed);
    }

    [Fact]
    public async Task A_runtime_reconnect_transition_drops_back_to_Monitor()
    {
        var (controller, fake) = await Connected();
        controller.Arm();

        fake.SimulateConnectionStateChange(ConnectionState.Reconnecting);

        Assert.Equal(ArmedState.Monitor, controller.Armed);
    }

    [Fact]
    public async Task A_runtime_fault_transition_drops_back_to_Monitor()
    {
        var (controller, fake) = await Connected();
        controller.Arm();

        fake.SimulateConnectionStateChange(ConnectionState.Faulted);

        Assert.Equal(ArmedState.Monitor, controller.Armed);
    }

    [Fact]
    public async Task Loading_a_new_document_while_armed_disarms()
    {
        var (controller, _) = await Connected();
        controller.Arm();

        controller.LoadDocument(FixtureLoader.StampingModule());

        Assert.Equal(ArmedState.Monitor, controller.Armed);
    }
}
