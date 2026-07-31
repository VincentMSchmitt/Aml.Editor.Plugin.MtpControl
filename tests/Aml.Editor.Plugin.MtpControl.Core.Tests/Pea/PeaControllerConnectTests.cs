using Xunit;
using Opc.Ua;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerConnectTests
{
    private static PeaController NewController(IPeaConnection connection) => new(_ => connection);

    /// <summary>An IPeaConnection whose ConnectAsync always throws, for the failure path.</summary>
    private sealed class ThrowingConnection : IPeaConnection
    {
        public ConnectionState State => ConnectionState.Disconnected;
        public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged { add { } remove { } }
        public Task<NodeResolutionReport> ConnectAsync(PeaModel model, CancellationToken ct) =>
            throw new PeaConnectionException(ConnectionPhase.Session, "simulated failure");
        public Task DisconnectAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<DataValue> ReadAsync(NodeRef node, CancellationToken ct) => throw new NotSupportedException();
        public Task WriteAsync<T>(NodeRef node, T value, CancellationToken ct) => throw new NotSupportedException();
        public Task<ISubscriptionHandle> SubscribeAsync(
            IEnumerable<NodeRef> nodes, Action<NodeRef, DataValue> onChange, CancellationToken ct) =>
            throw new NotSupportedException();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Connecting_without_a_loaded_document_throws()
    {
        var controller = NewController(new FakePeaConnection());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.ConnectAsync(
                new EndpointCandidate("X", "id", "opc.tcp://x:4840"), new PluginSettings(), sessionName: "test-session",
                applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None));
    }

    [Fact]
    public async Task Connecting_reports_Connected_and_the_resolution_report()
    {
        var controller = NewController(new FakePeaConnection());
        controller.LoadDocument(FixtureLoader.Bohrmodul());

        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        Assert.Equal(PeaControllerState.Connected, controller.State);
        Assert.NotNull(controller.NodeResolution);
        Assert.Equal(0, controller.NodeResolution!.UnresolvedCount);
    }

    [Fact]
    public async Task StateCur_updates_decode_into_the_snapshot()
    {
        var fake = new FakePeaConnection();
        var controller = NewController(fake);
        controller.LoadDocument(FixtureLoader.Bohrmodul());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        fake.Push(service.Nodes["StateCur"], new DataValue(new Variant((uint)64))); // Execute

        var snapshot = controller.Snapshot!.ByServiceRefId[service.RefId];
        Assert.Equal(StateCategory.Active, snapshot.State!.Value.Category);
        Assert.Equal("Execute", snapshot.State.Value.DisplayName);
    }

    [Fact]
    public async Task Procedure_cur_and_req_decode_into_the_snapshot()
    {
        var fake = new FakePeaConnection();
        var controller = NewController(fake);
        controller.LoadDocument(FixtureLoader.Bohrmodul());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        fake.Push(service.Nodes["ProcedureCur"], new DataValue(new Variant(2)));
        fake.Push(service.Nodes["ProcedureReq"], new DataValue(new Variant(2)));

        var snapshot = controller.Snapshot!.ByServiceRefId[service.RefId];
        Assert.Equal(2, snapshot.Procedure.CurrentId);
        Assert.Equal(2, snapshot.Procedure.RequestedId);
    }

    [Fact]
    public async Task A_service_with_no_updates_yet_reports_an_empty_stale_snapshot()
    {
        var controller = NewController(new FakePeaConnection());
        controller.LoadDocument(FixtureLoader.Bohrmodul());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        var snapshot = controller.Snapshot!.ByServiceRefId[service.RefId];
        Assert.Null(snapshot.State);
        Assert.True(snapshot.IsStale);
    }

    [Fact]
    public async Task Disconnect_returns_to_Extracted_and_stops_delivering_updates()
    {
        var fake = new FakePeaConnection();
        var controller = NewController(fake);
        controller.LoadDocument(FixtureLoader.Bohrmodul());
        var service = controller.Model!.Services[0];
        await controller.ConnectAsync(
            controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

        await controller.DisconnectAsync(CancellationToken.None);

        Assert.Equal(PeaControllerState.Extracted, controller.State);
        Assert.Null(controller.NodeResolution);

        // FakePeaConnection.Push after Disconnect would throw (RequireConnected) if it reached the
        // fake at all — proving the subscription was actually torn down, not merely ignored here.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fake.ReadAsync(service.Nodes["StateCur"], CancellationToken.None));
    }

    [Fact]
    public async Task A_connect_failure_leaves_the_controller_Faulted_with_the_message()
    {
        var controller = NewController(new ThrowingConnection());
        controller.LoadDocument(FixtureLoader.Bohrmodul());

        await Assert.ThrowsAsync<PeaConnectionException>(() =>
            controller.ConnectAsync(
                controller.EndpointCandidates[0], new PluginSettings(), sessionName: "test-session",
                applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None));

        Assert.Equal(PeaControllerState.Faulted, controller.State);
        Assert.Equal("simulated failure", controller.ConnectionError);
    }
}
