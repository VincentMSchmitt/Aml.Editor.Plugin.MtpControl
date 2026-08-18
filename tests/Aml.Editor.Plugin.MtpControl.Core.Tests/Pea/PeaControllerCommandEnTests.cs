using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;
using Opc.Ua;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerCommandEnTests
{
    [Fact]
    public async Task CommandEn_updates_decode_into_the_snapshot()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        fake.Push(service.Nodes["CommandEn"],
            new DataValue(new Variant((uint)(ServiceCommand.Start | ServiceCommand.Stop))));

        var permissions = controller.Snapshot!.ByServiceRefId[service.RefId].CommandEn;
        Assert.NotNull(permissions);
        Assert.True(permissions!.Value.Permits(ServiceCommand.Start));
        Assert.True(permissions.Value.Permits(ServiceCommand.Stop));
        Assert.False(permissions.Value.Permits(ServiceCommand.Abort));
    }

    [Fact]
    public async Task A_service_with_no_CommandEn_update_yet_has_no_permissions()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        Assert.Null(controller.Snapshot!.ByServiceRefId[service.RefId].CommandEn);
    }
}
