using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// The boundary between the OPC UA stack and everything above it. Opc.Ua <em>value</em> types cross
/// this seam — notably <see cref="DataValue"/>, which carries the StatusCode and SourceTimestamp the
/// staleness rule in parent §7.5 is built on. Opc.Ua <em>machinery</em> does not: no session, no
/// application configuration, no reconnect handler, no certificate validator.
///
/// Callbacks fire on SDK threads. This layer does no marshalling by design — the Dispatcher hop
/// belongs to whoever owns a Dispatcher.
/// </summary>
public interface IPeaConnection : IAsyncDisposable
{
    ConnectionState State { get; }

    event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    /// <summary>
    /// Opens a session and binds every node the model declares. A model whose nodes all fail to
    /// resolve still connects successfully and says so in the report; that is a degradation, not a
    /// connection failure.
    /// </summary>
    Task<NodeResolutionReport> ConnectAsync(PeaModel model, CancellationToken ct);

    Task DisconnectAsync(CancellationToken ct);

    Task<DataValue> ReadAsync(NodeRef node, CancellationToken ct);

    /// <summary>Throws <see cref="CommandNotPermittedException"/> if the node's Access byte lacks the write bit.</summary>
    Task WriteAsync<T>(NodeRef node, T value, CancellationToken ct);

    Task<ISubscriptionHandle> SubscribeAsync(
        IEnumerable<NodeRef> nodes, Action<NodeRef, DataValue> onChange, CancellationToken ct);
}
