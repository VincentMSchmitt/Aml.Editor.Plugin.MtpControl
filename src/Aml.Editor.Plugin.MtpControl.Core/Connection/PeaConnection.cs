using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Opc.Ua;
using Opc.Ua.Client;
using Opc.Ua.Configuration;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// The only type in this assembly that touches the OPC UA session machinery. Everything above it
/// sees <see cref="IPeaConnection"/>.
///
/// No fluent builder: the ~50 With* methods of GUIverse's OPCUAConnectorBuilder are deliberately not
/// ported (parent §4). No BouncyCastle certificate generator either — the SDK's own
/// CheckApplicationInstanceCertificatesAsync covers it on Windows/.NET, and GUIverse's workarounds
/// existed only for Unity/Android.
/// </summary>
/// <param name="options">Everything needed to open the session; validated at construction.</param>
/// <param name="trustDecider">Consulted for any server certificate that is not already trusted.</param>
public sealed class PeaConnection(PeaConnectionOptions options, ICertificateTrustDecider trustDecider)
    : IPeaConnection
{
    private readonly PeaConnectionOptions _options =
        options ?? throw new ArgumentNullException(nameof(options));

    private readonly ICertificateTrustDecider _trustDecider =
        trustDecider ?? throw new ArgumentNullException(nameof(trustDecider));

    private readonly List<string> _acceptedOnceThumbprints = [];
    private readonly Dictionary<string, NodeId> _bindings = new(StringComparer.Ordinal);
    private readonly List<Subscription> _subscriptions = [];

    private ApplicationConfiguration? _configuration;
    private ISession? _session;
    private SessionReconnectHandler? _reconnectHandler;
    private PeaModel? _model;
    private bool _disposed;

    /// <inheritdoc />
    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    /// <summary>How many initial-connect attempts the last ConnectAsync made. Test observability.</summary>
    public int ConnectAttemptsMade { get; private set; }

    /// <inheritdoc />
    public event EventHandler<ConnectionStateChangedEventArgs>? StateChanged;

    /// <summary>The connected server's namespace table, in index order. Empty when disconnected.</summary>
    public IReadOnlyList<string> ServerNamespaces =>
        _session is null
            ? []
            : Enumerable.Range(0, _session.NamespaceUris.Count)
                .Select(i => _session.NamespaceUris.GetString((uint)i))
                .ToList();

    /// <inheritdoc />
    public async Task<NodeResolutionReport> ConnectAsync(PeaModel model, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(model);
        ObjectDisposedException.ThrowIf(_disposed, this);

        _options.Validate();
        _model = model;
        ConnectAttemptsMade = 0;
        Transition(ConnectionState.Connecting);

        var delays = _options.InitialConnect.Delays().ToList();
        PeaConnectionException? last = null;

        for (var attempt = 1; attempt <= _options.InitialConnect.Attempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            ConnectAttemptsMade = attempt;

            try
            {
                using var perAttempt = CancellationTokenSource.CreateLinkedTokenSource(ct);
                perAttempt.CancelAfter(_options.InitialConnect.AttemptTimeout);

                var report = await ConnectOnceAsync(model, perAttempt.Token);
                AttachKeepAlive();
                Transition(ConnectionState.Connected);
                return report;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                await SafeCloseAsync();
                Transition(ConnectionState.Disconnected, "the connect attempt was cancelled");
                throw;
            }
            catch (CertificateRejectedException)
            {
                // A rejected certificate is a decision, not a transient fault. Retrying would
                // re-prompt the user for something they already declined.
                await SafeCloseAsync();
                Transition(ConnectionState.Faulted, "the server certificate was rejected");
                throw;
            }
            catch (Exception error)
            {
                await SafeCloseAsync();

                last = error as PeaConnectionException
                    ?? new PeaConnectionException(ConnectionPhase.Session, error.Message, error);

                if (attempt < _options.InitialConnect.Attempts)
                    await Task.Delay(delays[attempt - 1], ct);
            }
        }

        Transition(ConnectionState.Faulted, last?.Message);

        throw new PeaConnectionException(
            last?.Phase ?? ConnectionPhase.Session,
            $"Connecting to {_options.EndpointUrl} failed after "
            + $"{_options.InitialConnect.Attempts} attempt(s). Last error: {last?.Message}",
            last);
    }

    private async Task<NodeResolutionReport> ConnectOnceAsync(PeaModel model, CancellationToken ct)
    {
        _configuration = await BuildConfigurationAsync(ct);
        await EnsureClientCertificateAsync(_configuration, ct);

        var endpoint = await SelectMatchingEndpointAsync(_configuration, ct);
        _session = await CreateSessionAsync(_configuration, endpoint, ct);

        return ResolveNodes(model);
    }

    /// <inheritdoc />
    public async Task DisconnectAsync(CancellationToken ct)
    {
        await SafeCloseAsync();
        Transition(ConnectionState.Disconnected);
    }

    /// <summary>
    /// Whether the MTP permits writing this node: bit 1 of the OPC UA AccessLevel bitmask. Access 0
    /// — which is also what a malformed value parses to — blocks writes, the safe direction to fail.
    /// </summary>
    /// <summary>Whether a node's Access byte carries the write bit.</summary>
    /// <param name="node">The node to test.</param>
    /// <returns>True when writing is permitted by the MTP's own declaration.</returns>
    public static bool IsWritable(NodeRef node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return (node.Access & 2) != 0;
    }

    /// <inheritdoc />
    public async Task<DataValue> ReadAsync(NodeRef node, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(node);
        var nodeId = RequireBinding(node);

        // Reads are deliberately NOT gated on Access: a read the server refuses returns a Bad
        // StatusCode the staleness rule already handles, whereas a refused write has consequences.
        return await _session!.ReadValueAsync(nodeId, ct);
    }

    /// <inheritdoc />
    public async Task WriteAsync<T>(NodeRef node, T value, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(node);
        var nodeId = RequireBinding(node);

        if (!IsWritable(node))
            throw new CommandNotPermittedException(
                $"The MTP declares Access {node.Access} for '{node.Identifier}', which lacks the "
                + "write bit, so this node is not writable.");

        var request = new WriteValueCollection
        {
            new WriteValue
            {
                NodeId = nodeId,
                AttributeId = Attributes.Value,
                Value = new DataValue(new Variant(value))
            }
        };

        var response = await _session!.WriteAsync(null, request, ct);
        var status = response.Results[0];

        if (StatusCode.IsBad(status))
            throw new CommandRejectedException(
                status, $"The server rejected the write to '{node.Identifier}': {status}.");
    }

    /// <inheritdoc />
    public async Task<ISubscriptionHandle> SubscribeAsync(
        IEnumerable<NodeRef> nodes, Action<NodeRef, DataValue> onChange, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(onChange);
        RequireConnected();

        var subscription = new Subscription(_session!.DefaultSubscription)
        {
            PublishingInterval = (int)_options.Subscription.PublishingInterval.TotalMilliseconds,
            KeepAliveCount = _options.Subscription.KeepAliveCount,
            LifetimeCount = _options.Subscription.LifetimeCount
        };

        var bindings = new List<NodeRefBinding>();

        foreach (var node in nodes)
        {
            if (!_bindings.TryGetValue(BindingKey(node), out var nodeId))
            {
                // An unresolved node is omitted rather than monitored with a bogus NodeId.
                bindings.Add(new NodeRefBinding(
                    node, new NodeResolution(NodeResolutionKind.Unresolved, null, "not bound at connect time")));
                continue;
            }

            var item = new MonitoredItem(subscription.DefaultItem)
            {
                StartNodeId = nodeId,
                AttributeId = Attributes.Value,
                SamplingInterval = (int)_options.Subscription.SamplingInterval.TotalMilliseconds,
                QueueSize = _options.Subscription.QueueSize,
                DiscardOldest = _options.Subscription.DiscardOldest,
                DisplayName = node.Identifier
            };

            var captured = node;
            item.Notification += (_, args) =>
            {
                // Never throw into the SDK's notification thread (spec §6).
                try
                {
                    if (args.NotificationValue is MonitoredItemNotification notification)
                        onChange(captured, notification.Value);
                }
                catch (Exception error)
                {
                    Transition(State, $"a subscription callback failed: {error.Message}");
                }
            };

            subscription.AddItem(item);
            bindings.Add(new NodeRefBinding(
                node, new NodeResolution(NodeResolutionKind.ResolvedByUri, nodeId, null)));
        }

        _session.AddSubscription(subscription);
        await subscription.CreateAsync(ct);
        _subscriptions.Add(subscription);

        return new SubscriptionHandle(
            subscription,
            bindings.Where(b => b.Resolution.NodeId is not null).ToList(),
            this);
    }

    /// <summary>
    /// Runtime-drop recovery, driven off KeepAlive and owned by the SDK's SessionReconnectHandler.
    /// Deliberately separate from the initial-connect retry loop: they share no token and no
    /// schedule, so a patient initial backoff cannot throttle recovery here (parent §4.4).
    /// </summary>
    private void AttachKeepAlive()
    {
        if (_session is null) return;
        _session.KeepAlive += OnKeepAlive;
    }

    private void OnKeepAlive(ISession session, KeepAliveEventArgs e)
    {
        if (ServiceResult.IsGood(e.Status)) return;
        if (_reconnectHandler is not null) return;   // already recovering
        if (_disposed) return;

        Transition(ConnectionState.Reconnecting, $"the session's keep-alive failed: {e.Status}");

        _reconnectHandler = new SessionReconnectHandler(reconnectAbort: true);
        _reconnectHandler.BeginReconnect(
            session,
            (int)_options.Subscription.ReconnectPeriod.TotalMilliseconds,
            OnReconnectComplete);
    }

    private void OnReconnectComplete(object? sender, EventArgs e)
    {
        if (!ReferenceEquals(sender, _reconnectHandler)) return;

        var recovered = _reconnectHandler?.Session;
        _reconnectHandler?.Dispose();
        _reconnectHandler = null;

        if (recovered is null)
        {
            Transition(ConnectionState.Faulted, "reconnecting to the PEA failed");
            return;
        }

        // The handler may hand back a different session instance.
        if (!ReferenceEquals(recovered, _session))
        {
            if (_session is not null) _session.KeepAlive -= OnKeepAlive;
            _session = recovered;
            _session.KeepAlive += OnKeepAlive;
        }

        // Rebind: namespace indices can shift across a server restart, so a cached NodeId is not
        // trustworthy after recovery (parent §4.3).
        if (_model is not null)
        {
            try
            {
                ResolveNodes(_model);
            }
            catch (PeaConnectionException error)
            {
                Transition(ConnectionState.Faulted, error.Message);
                return;
            }
        }

        // Re-creating monitored items is async, but this is a synchronous SDK callback. Continue off
        // the SDK's thread rather than blocking it, with a catch-all so nothing throws into the SDK.
        _ = Task.Run(async () =>
        {
            try
            {
                await VerifyMonitoredItemsAsync(CancellationToken.None);
                Transition(ConnectionState.Connected);
            }
            catch (Exception error)
            {
                Transition(ConnectionState.Faulted, $"recovering subscriptions failed: {error.Message}");
            }
        });
    }

    /// <summary>
    /// SessionReconnectHandler may transfer subscriptions where the server supports it — GUIverse's
    /// session-only recovery could not. So verify rather than blindly re-subscribe, and re-create
    /// only what did not survive (parent §4.4's documented divergence).
    /// </summary>
    private async Task VerifyMonitoredItemsAsync(CancellationToken ct)
    {
        foreach (var subscription in _subscriptions.ToList())
        {
            var broken = subscription.MonitoredItems
                .Where(item => !item.Created || ServiceResult.IsBad(item.Status.Error))
                .ToList();

            if (broken.Count == 0) continue;

            try
            {
                await subscription.ApplyChangesAsync(ct);
            }
            catch (Exception error)
            {
                Transition(
                    ConnectionState.Reconnecting,
                    $"{broken.Count} monitored item(s) did not survive the reconnect and could not "
                    + $"be re-created: {error.Message}");
            }
        }
    }

    /// <summary>Keyed on namespace + identifier + kind, which is what makes a NodeRef unique.</summary>
    private static string BindingKey(NodeRef node) =>
        $"{node.Namespace} {node.Identifier} {node.Kind}";

    private NodeId RequireBinding(NodeRef node)
    {
        RequireConnected();

        if (!_bindings.TryGetValue(BindingKey(node), out var nodeId))
            throw new InvalidOperationException(
                $"'{node.Identifier}' was not bound at connect time, so it cannot be read or written. "
                + "Check the NodeResolutionReport returned by ConnectAsync.");

        return nodeId;
    }

    private void RequireConnected()
    {
        if (State is not (ConnectionState.Connected or ConnectionState.Reconnecting) || _session is null)
            throw new InvalidOperationException($"Not connected (state: {State}).");
    }

    private void Remove(Subscription subscription) => _subscriptions.Remove(subscription);

    private sealed class SubscriptionHandle(
        Subscription subscription, IReadOnlyList<NodeRefBinding> monitored, PeaConnection owner)
        : ISubscriptionHandle
    {
        public IReadOnlyList<NodeRefBinding> Monitored => monitored;

        public async ValueTask DisposeAsync()
        {
            try
            {
                await subscription.DeleteAsync(silent: true, CancellationToken.None);
            }
            catch (Exception)
            {
                // Deleting a subscription whose session is already gone must not throw from Dispose.
            }

            owner.Remove(subscription);
            subscription.Dispose();
        }
    }

    /// <summary>Closes the session and releases the SDK machinery behind it.</summary>
    /// <returns>A task that completes once everything is released.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await SafeCloseAsync();
        State = ConnectionState.Disconnected;
    }

    /// <summary>
    /// Empties the trusted-peer store. Test support: without it, a certificate trusted by an earlier
    /// run means the trust decider is never consulted and a rejection test asserts nothing.
    /// </summary>
    /// <param name="pki">The store layout whose trusted-peer folder is to be emptied.</param>
    public static void ClearTrustedPeerStore(PkiPaths pki)
    {
        ArgumentNullException.ThrowIfNull(pki);
        var certs = Path.Combine(pki.TrustedPeer, "certs");
        if (!Directory.Exists(certs)) return;
        foreach (var file in Directory.EnumerateFiles(certs)) File.Delete(file);
    }

    private async Task<ApplicationConfiguration> BuildConfigurationAsync(CancellationToken ct)
    {
        try
        {
            var configuration = new ApplicationConfiguration
            {
                ApplicationName = _options.ApplicationName,
                ApplicationType = ApplicationType.Client,
                ApplicationUri = $"urn:{System.Net.Dns.GetHostName()}:{_options.ApplicationName}",
                ProductUri = $"urn:{_options.ApplicationName}",

                SecurityConfiguration = new SecurityConfiguration
                {
                    // Never auto-accept. Every unknown certificate goes to the trust decider.
                    AutoAcceptUntrustedCertificates = false,
                    RejectSHA1SignedCertificates = true,
                    MinimumCertificateKeySize = 2048,

                    ApplicationCertificate = new CertificateIdentifier
                    {
                        StoreType = CertificateStoreType.Directory,
                        StorePath = _options.Pki.Own,
                        SubjectName = $"CN={_options.ApplicationName}, DC={System.Net.Dns.GetHostName()}"
                    },
                    TrustedPeerCertificates = new CertificateTrustList
                    {
                        StoreType = CertificateStoreType.Directory,
                        StorePath = _options.Pki.TrustedPeer
                    },
                    TrustedIssuerCertificates = new CertificateTrustList
                    {
                        StoreType = CertificateStoreType.Directory,
                        StorePath = _options.Pki.TrustedIssuer
                    },
                    RejectedCertificateStore = new CertificateTrustList
                    {
                        StoreType = CertificateStoreType.Directory,
                        StorePath = _options.Pki.Rejected
                    }
                },

                TransportQuotas = new TransportQuotas { OperationTimeout = 15000 },
                ClientConfiguration = new ClientConfiguration
                {
                    DefaultSessionTimeout = (int)_options.SessionTimeout.TotalMilliseconds
                }
            };

            await configuration.ValidateAsync(ApplicationType.Client, ct);

            configuration.CertificateValidator.CertificateValidation += OnCertificateValidation;

            return configuration;
        }
        catch (Exception error) when (error is not PeaConnectionException)
        {
            throw new PeaConnectionException(
                ConnectionPhase.Configuration,
                $"Building the OPC UA client configuration failed: {error.Message}. "
                + $"PKI root: {_options.Pki.Own}.", error);
        }
    }

    private async Task EnsureClientCertificateAsync(
        ApplicationConfiguration configuration, CancellationToken ct)
    {
        try
        {
            var instance = new ApplicationInstance(configuration);
            var hasCertificate =
                await instance.CheckApplicationInstanceCertificatesAsync(false, null, ct);

            if (!hasCertificate)
                throw new PeaConnectionException(
                    ConnectionPhase.Certificate,
                    "The client's own application certificate could not be created or loaded from "
                    + $"{_options.Pki.Own}.");
        }
        catch (Exception error) when (error is not PeaConnectionException)
        {
            throw new PeaConnectionException(
                ConnectionPhase.Certificate,
                $"Preparing the client certificate failed: {error.Message}", error);
        }
    }

    /// <summary>
    /// Discovers the server's endpoints and picks the one matching the requested mode AND policy.
    /// CoreClientUtils.SelectEndpoint is deliberately not used: it auto-picks the most secure
    /// endpoint, which is the silent downgrade this method exists to refuse.
    /// </summary>
    private async Task<EndpointDescription> SelectMatchingEndpointAsync(
        ApplicationConfiguration configuration, CancellationToken ct)
    {
        EndpointDescriptionCollection endpoints;
        try
        {
            using var discovery = DiscoveryClient.Create(new Uri(_options.EndpointUrl));
            endpoints = await discovery.GetEndpointsAsync(null, ct);
        }
        catch (Exception error)
        {
            throw new PeaConnectionException(
                ConnectionPhase.Discovery,
                $"Discovering endpoints at {_options.EndpointUrl} failed: {error.Message}", error);
        }

        var match = endpoints.FirstOrDefault(e =>
            e.SecurityMode == _options.SecurityMode
            && string.Equals(e.SecurityPolicyUri, _options.SecurityPolicyUri, StringComparison.Ordinal));

        if (match is not null) return match;

        var advertised = endpoints.Count == 0
            ? "none"
            : string.Join(", ", endpoints.Select(e => $"{e.SecurityMode}/{e.SecurityPolicyUri}"));

        throw new PeaConnectionException(
            ConnectionPhase.Discovery,
            $"{_options.EndpointUrl} does not advertise security mode {_options.SecurityMode} with "
            + $"policy '{_options.SecurityPolicyUri}'. Advertised: {advertised}. "
            + "Connecting with a weaker mode than requested is refused.");
    }

    /// <summary>What a server actually advertises — the Security tab's Discover button (design
    /// spec §2.3). Static and side-effect-free: no session, no certificate trust decision, just a
    /// read-only query, unlike everything else in this class.</summary>
    /// <param name="endpointUrl">The <c>opc.tcp://</c> endpoint to query.</param>
    /// <param name="ct">Cancels the query.</param>
    /// <returns>The distinct mode/policy pairs the server advertises.</returns>
    public static async Task<IReadOnlyList<(MessageSecurityMode Mode, string PolicyUri)>> DiscoverSecurityPoliciesAsync(
        string endpointUrl, CancellationToken ct)
    {
        using var discovery = DiscoveryClient.Create(new Uri(endpointUrl));
        var endpoints = await discovery.GetEndpointsAsync(null, ct);
        return endpoints
            .Select(e => (e.SecurityMode, e.SecurityPolicyUri))
            .Distinct()
            .ToList();
    }

    private async Task<ISession> CreateSessionAsync(
        ApplicationConfiguration configuration, EndpointDescription endpoint, CancellationToken ct)
    {
        try
        {
            var configured = new ConfiguredEndpoint(
                null, endpoint, EndpointConfiguration.Create(configuration));

            var session = await DefaultSessionFactory.Instance.CreateAsync(
                configuration,
                configured,
                updateBeforeConnect: false,
                checkDomain: false,
                sessionName: _options.SessionName,
                sessionTimeout: (uint)_options.SessionTimeout.TotalMilliseconds,
                identity: ToUserIdentity(_options.Identity),
                preferredLocales: null,
                ct: ct);

            if (session is not { Connected: true })
                throw new PeaConnectionException(
                    ConnectionPhase.Session,
                    $"The session to {endpoint.EndpointUrl} was created but is not connected.");

            return session;
        }
        catch (Exception error) when (error is not PeaConnectionException)
        {
            throw new PeaConnectionException(
                ConnectionPhase.Session,
                $"Creating a session at {endpoint.EndpointUrl} failed: {error.Message}", error);
        }
    }

    private NodeResolutionReport ResolveNodes(PeaModel model)
    {
        try
        {
            var report = NodeIdResolver.ResolveAll(model, _session!.NamespaceUris);

            _bindings.Clear();
            foreach (var service in model.Services)
                foreach (var (name, node) in service.Nodes)
                {
                    var resolution = report.ByKey[NodeResolutionReport.Key(service.RefId, name)];
                    if (resolution.NodeId is not null) _bindings[BindingKey(node)] = resolution.NodeId;
                }

            return report;
        }
        catch (Exception error)
        {
            throw new PeaConnectionException(
                ConnectionPhase.Resolution,
                $"Binding the MTP's nodes to this server's namespace table failed: {error.Message}",
                error);
        }
    }

    private static IUserIdentity ToUserIdentity(PeaUserIdentity identity) => identity switch
    {
        PeaUserIdentity.AnonymousIdentity => new UserIdentity(),
        PeaUserIdentity.UserName u => new UserIdentity(u.User, u.Password),
        PeaUserIdentity.Certificate c => new UserIdentity(c.Value),
        _ => throw new PeaConnectionException(
            ConnectionPhase.Session, $"Unsupported identity kind '{identity.GetType().Name}'.")
    };

    /// <summary>
    /// The SDK calls this synchronously, so the trust decision is awaited via GetAwaiter().GetResult().
    /// Acceptable here because a WPF decider marshals to its own Dispatcher internally, and because
    /// the alternative — accepting first and asking later — is not a choice a security layer gets.
    /// </summary>
    private void OnCertificateValidation(
        CertificateValidator sender, CertificateValidationEventArgs e)
    {
        var certificate = e.Certificate;
        var info = new CertificateInfo(
            certificate.Subject, certificate.Issuer, certificate.Thumbprint,
            certificate.NotBefore, certificate.NotAfter);

        if (_acceptedOnceThumbprints.Contains(certificate.Thumbprint))
        {
            e.Accept = true;
            return;
        }

        var decision = _trustDecider
            .DecideAsync(info, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        switch (decision)
        {
            case CertificateTrustDecision.TrustPermanently:
                e.Accept = true;
                e.AcceptAll = true;
                break;

            case CertificateTrustDecision.AcceptOnce:
                _acceptedOnceThumbprints.Add(certificate.Thumbprint);
                e.Accept = true;
                break;

            default:
                e.Accept = false;
                throw new CertificateRejectedException(certificate.Subject, certificate.Thumbprint);
        }
    }

    private async Task SafeCloseAsync()
    {
        if (_reconnectHandler is not null)
        {
            _reconnectHandler.CancelReconnect();
            _reconnectHandler.Dispose();
            _reconnectHandler = null;
        }

        if (_session is not null) _session.KeepAlive -= OnKeepAlive;

        foreach (var subscription in _subscriptions.ToList())
        {
            try
            {
                await subscription.DeleteAsync(silent: true, CancellationToken.None);
            }
            catch (Exception)
            {
                // Best effort during teardown.
            }

            subscription.Dispose();
        }

        _subscriptions.Clear();
        _bindings.Clear();

        if (_session is not null)
        {
            try
            {
                _ = await _session.CloseAsync(closeChannel: true, CancellationToken.None);
            }
            catch (Exception)
            {
                // A close that fails on an already-dead session must not mask the original fault.
            }

            _session.Dispose();
            _session = null;
        }

        if (_configuration is not null)
        {
            _configuration.CertificateValidator.CertificateValidation -= OnCertificateValidation;
            _configuration = null;
        }
    }

    private void Transition(ConnectionState state, string? reason = null)
    {
        State = state;
        StateChanged?.Invoke(this, new ConnectionStateChangedEventArgs(state, reason));
    }
}
