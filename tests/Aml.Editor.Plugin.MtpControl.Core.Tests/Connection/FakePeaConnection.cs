using Opc.Ua;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

/// <summary>
/// An <see cref="IPeaConnection"/> with no server behind it. This is how phases 4 and 5 test the
/// state machine, command gating, arming and staleness offline — the design's answer to having no
/// mock OPC UA server (parent §9).
/// </summary>
internal sealed class FakePeaConnection : IPeaConnection
{
    private readonly Dictionary<string, DataValue> _staged = [];
    private readonly List<FakeSubscription> _subscriptions = [];
    private readonly List<(NodeRef Node, object? Value)> _writes = [];
    private bool _disposed;

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    /// <summary>Every write that got past the Access gate, in order.</summary>
    internal IReadOnlyList<(NodeRef Node, object? Value)> Writes => _writes;

    /// <summary>Nodes to report as unresolved from the next ConnectAsync, keyed by identifier.</summary>
    internal HashSet<string> UnresolvableIdentifiers { get; } = [];

    internal void Stage(NodeRef node, DataValue value) => _staged[node.Identifier] = value;

    /// <summary>Delivers a value to every live subscription monitoring this node.</summary>
    internal void Push(NodeRef node, DataValue value)
    {
        _staged[node.Identifier] = value;
        foreach (var subscription in _subscriptions.ToList())
            subscription.Deliver(node, value);
    }

    /// <summary>Fires StateChanged without going through Connect/Disconnect — simulates an
    /// unsolicited runtime transition (a reconnect or fault) for arming tests.</summary>
    internal void SimulateConnectionStateChange(ConnectionState state) => Transition(state);

    public Task<NodeResolutionReport> ConnectAsync(PeaModel model, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(model);
        Transition(ConnectionState.Connecting);

        var byKey = new Dictionary<string, NodeResolution>();
        foreach (var service in model.Services)
            foreach (var (name, node) in service.Nodes)
                byKey[NodeResolutionReport.Key(service.RefId, name)] =
                    UnresolvableIdentifiers.Contains(node.Identifier)
                        ? new NodeResolution(NodeResolutionKind.Unresolved, null, "staged as unresolvable")
                        : new NodeResolution(
                            NodeResolutionKind.ResolvedByUri, new NodeId(node.Identifier, 4), null);

        Transition(ConnectionState.Connected);
        return Task.FromResult(new NodeResolutionReport(byKey));
    }

    public Task DisconnectAsync(CancellationToken ct)
    {
        Transition(ConnectionState.Disconnected);
        return Task.CompletedTask;
    }

    public Task<DataValue> ReadAsync(NodeRef node, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(node);
        RequireConnected();

        return Task.FromResult(_staged.TryGetValue(node.Identifier, out var value)
            ? value
            : new DataValue(Variant.Null, StatusCodes.BadNodeIdUnknown, DateTime.UtcNow));
    }

    public Task WriteAsync<T>(NodeRef node, T value, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(node);
        RequireConnected();

        if ((node.Access & 2) == 0)
            throw new CommandNotPermittedException(
                $"'{node.Identifier}' declares Access {node.Access}, which lacks the write bit.");

        _writes.Add((node, value));
        return Task.CompletedTask;
    }

    public Task<ISubscriptionHandle> SubscribeAsync(
        IEnumerable<NodeRef> nodes, Action<NodeRef, DataValue> onChange, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(onChange);
        RequireConnected();

        var bindings = nodes
            .Select(n => new NodeRefBinding(
                n, new NodeResolution(NodeResolutionKind.ResolvedByUri, new NodeId(n.Identifier, 4), null)))
            .ToList();

        var subscription = new FakeSubscription(bindings, onChange, this);
        _subscriptions.Add(subscription);
        return Task.FromResult<ISubscriptionHandle>(subscription);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await DisconnectAsync(CancellationToken.None);
    }

    private void RequireConnected()
    {
        if (State != ConnectionState.Connected)
            throw new InvalidOperationException($"Not connected (state: {State}).");
    }

    private void Transition(ConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(state));
    }

    private void Remove(FakeSubscription subscription) => _subscriptions.Remove(subscription);

    private sealed class FakeSubscription(
        IReadOnlyList<NodeRefBinding> monitored,
        Action<NodeRef, DataValue> onChange,
        FakePeaConnection owner) : ISubscriptionHandle
    {
        public IReadOnlyList<NodeRefBinding> Monitored => monitored;

        internal void Deliver(NodeRef node, DataValue value)
        {
            if (monitored.Any(m => m.Node.Identifier == node.Identifier)) onChange(node, value);
        }

        public ValueTask DisposeAsync()
        {
            owner.Remove(this);
            return ValueTask.CompletedTask;
        }
    }
}
