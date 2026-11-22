using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;
using Aml.Engine.CAEX;
using Opc.Ua;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

/// <summary>
/// The controller reads every document through <see cref="MtpLoader"/>: it keeps the version decision on success
/// and on refusal, lets the user force another version while nothing is connected, resets that override on every
/// load, and signals a refusal exactly once per load.
/// </summary>
public class PeaControllerVersionTests
{
    private const string Tia20 = "TiaBohrmodul_Mtp20.aml";

    [Fact]
    public void A_2_0_document_is_read_with_the_2_0_profile()
    {
        var controller = new PeaController();

        controller.LoadDocument(FixtureLoader.Load(Tia20));

        Assert.Equal(PeaControllerState.Extracted, controller.State);
        Assert.Equal(MtpVersion.Mtp20, controller.VersionInfo!.InUse);
        Assert.Equal(VersionSource.Declared, controller.VersionInfo.Source);
        Assert.Null(controller.ForcedVersion);
        Assert.Equal(42, Assert.Single(controller.Model!.Services).Nodes.Count);
        Assert.Equal("opc.tcp://192.168.0.1:4840", Assert.Single(controller.EndpointCandidates).Url);
    }

    [Fact]
    public void A_refused_document_keeps_its_version_info_and_reports_the_reason()
    {
        var controller = new PeaController();

        controller.LoadDocument(FixtureLoader.Load("Declared_2_1_0.aml"));

        Assert.Equal(PeaControllerState.Idle, controller.State);
        Assert.Null(controller.Model);
        Assert.True(controller.VersionInfo!.IsRefused);
        Assert.Equal("2.1.0", controller.VersionInfo.DeclaredVersion);
        Assert.Equal(controller.VersionInfo.RefusalReason, controller.ExtractionError);
    }

    [Fact]
    public void A_refusal_is_signalled_once_per_load()
    {
        var controller = new PeaController();
        var refusals = new List<MtpVersionInfo>();
        controller.VersionRefused += (_, info) => refusals.Add(info);

        controller.LoadDocument(FixtureLoader.Load("Undeclared_Ambiguous.aml"));
        controller.ForceVersion(MtpVersion.Mtp11);
        controller.ForceVersion(null); // back to Auto: refused again, but this is not a new load

        var refusal = Assert.Single(refusals);
        Assert.True(refusal.IsRefused);
        Assert.True(controller.VersionInfo!.IsRefused);

        controller.LoadDocument(FixtureLoader.Load("Undeclared_Ambiguous.aml"));

        Assert.Equal(2, refusals.Count);
    }

    [Fact]
    public void A_supported_document_or_one_that_is_not_an_MTP_signals_no_refusal()
    {
        var controller = new PeaController();
        var refusals = 0;
        controller.VersionRefused += (_, _) => refusals++;

        controller.LoadDocument(FixtureLoader.DrillingModule());
        controller.LoadDocument(FixtureLoader.Load(Tia20));
        controller.LoadDocument(CAEXDocument.New_CAEXDocument()); // not an MTP at all: an error, not a version refusal

        Assert.Equal(0, refusals);
    }

    [Fact]
    public void IsMtp_tells_a_refused_MTP_from_a_document_that_is_no_MTP()
    {
        var controller = new PeaController();

        controller.LoadDocument(FixtureLoader.Load("Declared_2_1_0.aml"));
        Assert.True(controller.IsMtp);
        Assert.True(controller.VersionInfo!.IsRefused);

        controller.LoadDocument(CAEXDocument.New_CAEXDocument());
        Assert.False(controller.IsMtp);
        Assert.True(controller.VersionInfo!.IsRefused);

        controller.LoadDocument(FixtureLoader.Load(Tia20));
        Assert.True(controller.IsMtp);

        controller.UnloadDocument();
        Assert.False(controller.IsMtp);
    }

    [Fact]
    public void The_refusal_signal_follows_the_state_change()
    {
        var controller = new PeaController();
        var order = new List<string>();
        controller.Changed += (_, _) => order.Add("changed");
        controller.VersionRefused += (_, _) => order.Add($"refused:{controller.State}");

        controller.LoadDocument(FixtureLoader.Load("Declared_2_1_0.aml"));

        Assert.Equal(["changed", "refused:Idle"], order);
    }

    [Fact]
    public void Forcing_re_extracts_the_loaded_document_with_the_forced_profile()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.Load(Tia20));
        var changes = 0;
        controller.Changed += (_, _) => changes++;

        controller.ForceVersion(MtpVersion.Mtp11);

        Assert.Equal(MtpVersion.Mtp11, controller.ForcedVersion);
        Assert.Equal(MtpVersion.Mtp11, controller.VersionInfo!.InUse);
        Assert.Equal(MtpVersion.Mtp20, controller.VersionInfo.FileVersion);
        Assert.Equal(VersionSource.Forced, controller.VersionInfo.Source);
        Assert.Equal(VersionSource.Forced, controller.Model!.Version!.Source);
        Assert.Empty(Assert.Single(controller.Model.Services).Nodes); // the 1.1 profile finds no 2.0 DataAssemblies
        Assert.Empty(controller.EndpointCandidates);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void Forcing_Auto_returns_to_the_detected_version()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.Load(Tia20));
        controller.ForceVersion(MtpVersion.Mtp11);

        controller.ForceVersion(null);

        Assert.Null(controller.ForcedVersion);
        Assert.Equal(MtpVersion.Mtp20, controller.VersionInfo!.InUse);
        Assert.Equal(VersionSource.Declared, controller.VersionInfo.Source);
        Assert.Equal(42, Assert.Single(controller.Model!.Services).Nodes.Count);
    }

    [Fact]
    public void Forcing_makes_an_ambiguous_document_readable()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.Load("Undeclared_Ambiguous.aml"));
        Assert.Equal(PeaControllerState.Idle, controller.State);

        controller.ForceVersion(MtpVersion.Mtp20);

        Assert.Equal(PeaControllerState.Extracted, controller.State);
        Assert.NotNull(controller.Model);
        Assert.Null(controller.ExtractionError);
        Assert.Equal(MtpVersion.Mtp20, controller.VersionInfo!.InUse);
    }

    [Fact]
    public void Forcing_a_document_that_declares_an_unsupported_version_throws()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.Load("Declared_2_1_0.aml"));

        Assert.Throws<InvalidOperationException>(() => controller.ForceVersion(MtpVersion.Mtp20));
        Assert.True(controller.VersionInfo!.IsRefused);
        Assert.Null(controller.ForcedVersion);
    }

    [Fact]
    public void Forcing_with_no_document_loaded_throws()
    {
        Assert.Throws<InvalidOperationException>(() => new PeaController().ForceVersion(MtpVersion.Mtp11));
    }

    [Fact]
    public async Task Forcing_while_connected_throws_and_leaves_the_connection_alone()
    {
        var controller = new PeaController(_ => new FakePeaConnection());
        controller.LoadDocument(FixtureLoader.Load(Tia20));
        await Connect(controller);

        Assert.Throws<InvalidOperationException>(() => controller.ForceVersion(MtpVersion.Mtp11));
        Assert.Equal(PeaControllerState.Connected, controller.State);
        Assert.Equal(MtpVersion.Mtp20, controller.VersionInfo!.InUse);
    }

    [Fact]
    public async Task Forcing_while_a_connect_is_in_flight_throws()
    {
        var connection = new PendingConnection();
        var controller = new PeaController(_ => connection);
        controller.LoadDocument(FixtureLoader.Load(Tia20));

        var connecting = Connect(controller);
        Assert.Equal(PeaControllerState.Connecting, controller.State);

        Assert.Throws<InvalidOperationException>(() => controller.ForceVersion(MtpVersion.Mtp11));

        connection.Fail();
        await Assert.ThrowsAsync<PeaConnectionException>(() => connecting);
    }

    [Fact]
    public async Task Forcing_after_a_failed_connect_is_allowed_and_clears_the_stale_failure()
    {
        var connection = new PendingConnection();
        var controller = new PeaController(_ => connection);
        controller.LoadDocument(FixtureLoader.Load(Tia20));
        var connecting = Connect(controller);
        connection.Fail();
        await Assert.ThrowsAsync<PeaConnectionException>(() => connecting);
        Assert.Equal(PeaControllerState.Faulted, controller.State);

        controller.ForceVersion(MtpVersion.Mtp11);

        Assert.Equal(PeaControllerState.Extracted, controller.State);
        Assert.Null(controller.ConnectionError);
    }

    [Fact]
    public void Every_new_load_resets_the_override_to_Auto()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.Load(Tia20));
        controller.ForceVersion(MtpVersion.Mtp11);

        controller.LoadDocument(FixtureLoader.Load(Tia20));

        Assert.Null(controller.ForcedVersion);
        Assert.Equal(MtpVersion.Mtp20, controller.VersionInfo!.InUse);
        Assert.Equal(VersionSource.Declared, controller.VersionInfo.Source);
    }

    [Fact]
    public void Unloading_clears_the_version_state()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.Load(Tia20));
        controller.ForceVersion(MtpVersion.Mtp11);

        controller.UnloadDocument();

        Assert.Null(controller.VersionInfo);
        Assert.Null(controller.ForcedVersion);
    }

    /// <summary>After an endpoint write the model is re-extracted with the profile in use, not always 1.1.</summary>
    [Fact]
    public async Task An_endpoint_write_on_a_2_0_document_refreshes_the_model_through_the_2_0_profile()
    {
        var controller = new PeaController();
        controller.LoadDocument(FixtureLoader.Load(Tia20), new MtpSource.EditorDocument("C:\\tia20.aml"));
        var server = Assert.Single(controller.EndpointCandidates);

        await controller.WriteEndpointToDocumentAsync(server.ElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        Assert.Equal("opc.tcp://new-host:4840", Assert.Single(controller.EndpointCandidates).Url);
        Assert.Equal(42, Assert.Single(controller.Model!.Services).Nodes.Count);
        Assert.Equal(MtpVersion.Mtp20, controller.Model.Version!.InUse);
    }

    private static Task Connect(PeaController controller) =>
        controller.ConnectAsync(
            new EndpointCandidate("X", "id", "opc.tcp://x:4840"), new PluginSettings(), sessionName: "test-session",
            applicationName: "test-app", sessionTimeout: TimeSpan.FromSeconds(30), CancellationToken.None);

    /// <summary>A connection whose connect stays in flight until the test fails it.</summary>
    private sealed class PendingConnection : IPeaConnection
    {
        private readonly TaskCompletionSource<NodeResolutionReport> _connect =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Fail() => _connect.SetException(new PeaConnectionException(ConnectionPhase.Session, "simulated failure"));

        public ConnectionState State => ConnectionState.Disconnected;
        public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged { add { } remove { } }
        public Task<NodeResolutionReport> ConnectAsync(PeaModel model, CancellationToken ct) => _connect.Task;
        public Task DisconnectAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<DataValue> ReadAsync(NodeRef node, CancellationToken ct) => throw new NotSupportedException();
        public Task WriteAsync<T>(NodeRef node, T value, CancellationToken ct) => throw new NotSupportedException();
        public Task<ISubscriptionHandle> SubscribeAsync(
            IEnumerable<NodeRef> nodes, Action<NodeRef, DataValue> onChange, CancellationToken ct) =>
            throw new NotSupportedException();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
