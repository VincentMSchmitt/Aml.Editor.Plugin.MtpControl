using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Opc.Ua;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

public class FakePeaConnectionTests
{
    private static PeaModel Model() => MtpModelExtractor.Extract(FixtureLoader.StampingModule(), Mtp11Profile.Instance).Value!;

    [Fact]
    public async Task It_starts_disconnected_and_reports_transitions()
    {
        await using var connection = new FakePeaConnection();
        var seen = new List<ConnectionState>();
        connection.StateChanged += (_, e) => seen.Add(e.State);

        Assert.Equal(ConnectionState.Disconnected, connection.State);

        await connection.ConnectAsync(Model(), CancellationToken.None);
        Assert.Equal(ConnectionState.Connected, connection.State);

        await connection.DisconnectAsync(CancellationToken.None);
        Assert.Equal(ConnectionState.Disconnected, connection.State);

        Assert.Equal(
            [ConnectionState.Connecting, ConnectionState.Connected, ConnectionState.Disconnected],
            seen);
    }

    [Fact]
    public async Task It_resolves_every_node_of_the_model_by_default()
    {
        await using var connection = new FakePeaConnection();

        var report = await connection.ConnectAsync(Model(), CancellationToken.None);

        Assert.Equal(0, report.UnresolvedCount);
        Assert.Equal(Model().Services.Sum(s => s.Nodes.Count), report.ByKey.Count);
    }

    [Fact]
    public async Task Reads_return_what_was_staged()
    {
        await using var connection = new FakePeaConnection();
        var model = Model();
        await connection.ConnectAsync(model, CancellationToken.None);
        var node = model.Services[0].Nodes["StateCur"];
        connection.Stage(node, new DataValue(new Variant((uint)4)));

        var value = await connection.ReadAsync(node, CancellationToken.None);

        Assert.Equal((uint)4, value.Value);
    }

    [Fact]
    public async Task Writes_are_recorded_and_gated_on_the_access_write_bit()
    {
        await using var connection = new FakePeaConnection();
        var model = Model();
        await connection.ConnectAsync(model, CancellationToken.None);

        var writable = model.Services[0].Nodes["CommandOp"];
        await connection.WriteAsync(writable, (uint)2, CancellationToken.None);
        Assert.Equal((uint)2, Assert.Single(connection.Writes).Value);

        var readOnly = model.Services[0].Nodes["StateCur"];
        await Assert.ThrowsAsync<CommandNotPermittedException>(
            () => connection.WriteAsync(readOnly, (uint)1, CancellationToken.None));
    }

    [Fact]
    public async Task Subscription_callbacks_fire_when_a_value_is_pushed()
    {
        await using var connection = new FakePeaConnection();
        var model = Model();
        await connection.ConnectAsync(model, CancellationToken.None);
        var node = model.Services[0].Nodes["StateCur"];

        var received = new List<DataValue>();
        await using var handle = await connection.SubscribeAsync(
            [node], (_, value) => received.Add(value), CancellationToken.None);

        connection.Push(node, new DataValue(new Variant((uint)16)));

        Assert.Equal((uint)16, Assert.Single(received).Value);
    }

    [Fact]
    public async Task Disposing_a_subscription_handle_stops_the_callbacks()
    {
        await using var connection = new FakePeaConnection();
        var model = Model();
        await connection.ConnectAsync(model, CancellationToken.None);
        var node = model.Services[0].Nodes["StateCur"];

        var received = new List<DataValue>();
        var handle = await connection.SubscribeAsync(
            [node], (_, value) => received.Add(value), CancellationToken.None);
        await handle.DisposeAsync();

        connection.Push(node, new DataValue(new Variant((uint)16)));

        Assert.Empty(received);
    }

    [Fact]
    public async Task Reading_before_connecting_throws()
    {
        await using var connection = new FakePeaConnection();
        var node = Model().Services[0].Nodes["StateCur"];

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => connection.ReadAsync(node, CancellationToken.None));
    }

    [Fact]
    public async Task Disposal_is_idempotent()
    {
        var connection = new FakePeaConnection();
        await connection.ConnectAsync(Model(), CancellationToken.None);

        await connection.DisposeAsync();
        await connection.DisposeAsync();

        Assert.Equal(ConnectionState.Disconnected, connection.State);
    }
}
