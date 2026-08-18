using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;
using Opc.Ua;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerModeTests
{
    private static async Task<(PeaController Controller, FakePeaConnection Fake, string ServiceRefId)> Connected()
    {
        var fake = new FakePeaConnection();
        var controller = new PeaController(_ => fake);
        controller.LoadDocument(FixtureLoader.DrillingModule());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);
        return (controller, fake, service.RefId);
    }

    [Fact]
    public async Task Exactly_one_true_operation_flag_is_reported_as_active()
    {
        var (controller, fake, refId) = await Connected();
        var service = controller.Model!.Services.Single(s => s.RefId == refId);

        fake.Push(service.Nodes["StateOffAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateOpAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateAutAct"], new DataValue(new Variant(true)));

        var mode = controller.Snapshot!.ByServiceRefId[refId].OperationMode;
        Assert.Equal("Automatic", mode.Active);
    }

    [Fact]
    public async Task Zero_true_operation_flags_report_no_active_mode()
    {
        var (controller, fake, refId) = await Connected();
        var service = controller.Model!.Services.Single(s => s.RefId == refId);

        fake.Push(service.Nodes["StateOffAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateOpAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["StateAutAct"], new DataValue(new Variant(false)));

        Assert.Null(controller.Snapshot!.ByServiceRefId[refId].OperationMode.Active);
    }

    [Fact]
    public async Task More_than_one_true_operation_flag_is_never_guessed()
    {
        var (controller, fake, refId) = await Connected();
        var service = controller.Model!.Services.Single(s => s.RefId == refId);

        fake.Push(service.Nodes["StateOffAct"], new DataValue(new Variant(true)));
        fake.Push(service.Nodes["StateOpAct"], new DataValue(new Variant(true)));

        Assert.Null(controller.Snapshot!.ByServiceRefId[refId].OperationMode.Active);
    }

    [Fact]
    public async Task Source_mode_decodes_the_same_way_with_only_two_flags()
    {
        var (controller, fake, refId) = await Connected();
        var service = controller.Model!.Services.Single(s => s.RefId == refId);

        fake.Push(service.Nodes["SrcIntAct"], new DataValue(new Variant(false)));
        fake.Push(service.Nodes["SrcExtAct"], new DataValue(new Variant(true)));

        Assert.Equal("Ext", controller.Snapshot!.ByServiceRefId[refId].SourceMode.Active);
    }

    [Fact]
    public async Task StateChannel_and_SrcChannel_decode_independently_of_the_active_flags()
    {
        var (controller, fake, refId) = await Connected();
        var service = controller.Model!.Services.Single(s => s.RefId == refId);

        fake.Push(service.Nodes["StateChannel"], new DataValue(new Variant((uint)0)));
        fake.Push(service.Nodes["SrcChannel"], new DataValue(new Variant((uint)1)));

        var snapshot = controller.Snapshot!.ByServiceRefId[refId];
        Assert.Equal("Operator", snapshot.OperationMode.Channel!.Value.DisplayName);
        Assert.Equal("Automatic", snapshot.SourceMode.Channel!.Value.DisplayName);
    }
}
