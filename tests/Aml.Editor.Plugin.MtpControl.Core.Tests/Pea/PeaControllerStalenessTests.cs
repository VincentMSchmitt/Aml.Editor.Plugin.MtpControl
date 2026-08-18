using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;
using Opc.Ua;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerStalenessTests
{
    [Fact]
    public async Task A_fresh_update_is_not_stale()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        fake.Push(service.Nodes["StateCur"], new DataValue(new Variant((uint)16))); // Idle

        Assert.False(controller.Snapshot!.ByServiceRefId[service.RefId].IsStale);
    }

    [Fact]
    public async Task A_bad_status_code_is_stale_even_though_it_just_arrived()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        fake.Push(service.Nodes["StateCur"], new DataValue(Variant.Null, StatusCodes.BadNoCommunication, DateTime.UtcNow));

        Assert.True(controller.Snapshot!.ByServiceRefId[service.RefId].IsStale);
    }

    [Fact]
    public async Task A_service_that_has_never_received_any_value_is_stale()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        Assert.True(controller.Snapshot!.ByServiceRefId[service.RefId].IsStale);
    }
}
