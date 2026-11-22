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
    /// <summary>Where the session currently stands.</summary>
    ConnectionState State { get; }

    /// <summary>Raised on every state move. Fires on an SDK thread, never marshalled here.</summary>
    event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    /// <summary>
    /// Opens a session and binds every node the model declares. A model whose nodes all fail to
    /// resolve still connects successfully and says so in the report; that is a degradation, not a
    /// connection failure.
    /// </summary>
    /// <param name="model">The extracted PEA, supplying every node to bind.</param>
    /// <param name="ct">Cancels the attempt, including its retry schedule.</param>
    /// <returns>How each node bound, so degradation is visible at connect time.</returns>
    /// <exception cref="PeaConnectionException">The session could not be opened.</exception>
    /// <exception cref="CertificateRejectedException">The trust decider declined the certificate.</exception>
    Task<NodeResolutionReport> ConnectAsync(PeaModel model, CancellationToken ct);

    /// <summary>Closes the session and its subscriptions.</summary>
    /// <param name="ct">Cancels the close.</param>
    /// <returns>A task that completes once the session is closed.</returns>
    Task DisconnectAsync(CancellationToken ct);

    /// <summary>Reads one node's current value.</summary>
    /// <param name="node">The node to read.</param>
    /// <param name="ct">Cancels the read.</param>
    /// <returns>The value with its StatusCode and SourceTimestamp, both needed for staleness.</returns>
    Task<DataValue> ReadAsync(NodeRef node, CancellationToken ct);

    /// <summary>Throws <see cref="CommandNotPermittedException"/> if the node's Access byte lacks the write bit.</summary>
    /// <typeparam name="T">The value's type; must match what the node expects.</typeparam>
    /// <param name="node">The node to write.</param>
    /// <param name="value">The value to write.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>A task that completes when the server has accepted the write.</returns>
    /// <exception cref="CommandRejectedException">The server returned a Bad status.</exception>
    Task WriteAsync<T>(NodeRef node, T value, CancellationToken ct);

    /// <summary>Subscribes to a set of nodes, reporting every change through a callback.</summary>
    /// <param name="nodes">The nodes to monitor. Unresolved ones are dropped, not silently included.</param>
    /// <param name="onChange">Called per change, on an SDK thread — marshal before touching UI.</param>
    /// <param name="ct">Cancels setting the subscription up.</param>
    /// <returns>A handle that stops the subscription when disposed.</returns>
    Task<ISubscriptionHandle> SubscribeAsync(
        IEnumerable<NodeRef> nodes, Action<NodeRef, DataValue> onChange, CancellationToken ct);
}
