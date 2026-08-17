using Opc.Ua;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Containers;
using Aml.Editor.Plugin.MtpControl.Core.Credentials;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Pea;

/// <summary>
/// Owns one PEA's document lifecycle and, once connected, its live read-only state. See design
/// spec docs/superpowers/specs/2026-07-30-read-only-panel-design.md §2.1.
/// </summary>
public sealed class PeaController : IAsyncDisposable
{
    /// <summary>The service-level variables this phase subscribes to (design spec §2.3).</summary>
    private static readonly string[] SubscribedServiceVariables =
    [
        "StateCur", "ProcedureCur", "ProcedureReq",
        "StateChannel", "StateOffAct", "StateOpAct", "StateAutAct",
        "SrcChannel", "SrcIntAct", "SrcExtAct",
        "WQC", "OSLevel", "CommandEn"
    ];

    private readonly Func<PeaConnectionOptions, IPeaConnection> _connectionFactory;
    private readonly Func<string, ICredentialStore> _credentialStoreFactory;
    private readonly Dictionary<string, Accumulator> _accumulators = new();
    private readonly Dictionary<NodeRef, RoutingTarget> _routing = new();

    private IPeaConnection? _connection;
    private readonly IReadOnlyList<IEndpointWriter> _endpointWriters =
        [new EditorDocumentEndpointWriter(), new ContainerRepackEndpointWriter()];
    private readonly IContainerRepacker _containerRepacker = new ContainerRepacker();
    private CAEXDocument? _document;
    private string? _lastWrittenEndpointUrl;

    public PeaController(
        Func<PeaConnectionOptions, IPeaConnection>? connectionFactory = null,
        Func<string, ICredentialStore>? credentialStoreFactory = null,
        ArmedState initialArmedState = ArmedState.Monitor)
    {
        _connectionFactory = connectionFactory
            ?? (_ => throw new InvalidOperationException("No connection factory configured."));
        _credentialStoreFactory = credentialStoreFactory ?? (_ => new NullCredentialStore());
        Armed = initialArmedState;
    }

    public PeaControllerState State { get; private set; } = PeaControllerState.Idle;

    public PeaModel? Model { get; private set; }

    public MtpSource? Source { get; private set; }

    /// <summary>
    /// True when the <see cref="CAEXDocument"/> currently loaded is the editor's own live
    /// instance rather than a copy this plugin parsed itself. Deliberately not derivable from
    /// <see cref="Source"/>: a picked container also ends up on the editor's live document,
    /// because the container route hands the extracted AML to <c>OpenCAEXFile</c> and takes the
    /// instance back from the host's <c>DocumentLoaded</c> callback. Only the
    /// <c>CAEXDocument.LoadFromFile</c> fallback in <c>PeaPanelViewModel</c> produces a private
    /// parse, and the default of <c>false</c> covers it without a branch (spec 2026-08-15 §3).
    /// </summary>
    public bool IsEditorDocument { get; private set; }

    /// <summary>
    /// The CAEX element a service row was extracted from, resolved against the document loaded
    /// right now — never a reference captured at extraction time. Null when nothing is loaded, the
    /// <paramref name="refId"/> names no service, the service carries no element id, or the
    /// document no longer contains it.
    /// </summary>
    public InternalElementType? TryGetServiceElement(string refId)
    {
        if (_document is null || Model is null) return null;

        var service = Model.Services.FirstOrDefault(s => s.RefId == refId);
        return service is null ? null : ServiceElementLocator.Find(_document, service.ElementId);
    }

    public ArmedState Armed { get; private set; }

    /// <summary>Throws unless a connection is live — arming with nothing connected is meaningless.</summary>
    public void Arm()
    {
        if (State != PeaControllerState.Connected)
            throw new InvalidOperationException("Cannot arm without a live connection.");
        Armed = ArmedState.Control;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Always allowed; a no-op if already Monitor.</summary>
    public void Disarm()
    {
        if (Armed == ArmedState.Monitor) return;
        Armed = ArmedState.Monitor;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<EndpointCandidate> EndpointCandidates => Model?.EndpointCandidates ?? [];

    /// <summary>Set when <see cref="LoadDocument"/> was given a document that is not an MTP.</summary>
    public string? ExtractionError { get; private set; }

    /// <summary>Set when the most recent <see cref="ConnectAsync"/> failed.</summary>
    public string? ConnectionError { get; private set; }

    /// <summary>Per-node resolution outcome from the most recent successful connect.</summary>
    public NodeResolutionReport? NodeResolution { get; private set; }

    /// <summary>The endpoint URL the live connection is actually using — not necessarily the MTP's
    /// declared value, since a caller may pass an <see cref="EndpointCandidate"/> with an overridden
    /// <c>Url</c> into <see cref="ConnectAsync"/>. Null whenever <see cref="State"/> isn't
    /// <see cref="PeaControllerState.Connected"/>.</summary>
    public string? ConnectedEndpointUrl { get; private set; }

    /// <summary>Session-scoped override of the MTP's declared endpoint URL, set from the Settings
    /// window. It lives here rather than on the panel view model because it is per-document state,
    /// and every other per-document field is already cleared by <see cref="LoadDocument"/> and
    /// <see cref="UnloadDocument"/> — keeping it outside was the whole of the stale-endpoint defect,
    /// where the previous document's override was silently applied to the next document's
    /// candidate.</summary>
    public string? EndpointUrlOverride { get; set; }

    /// <summary>Live state of every service, or null before the document has ever been loaded.</summary>
    public PeaSnapshot? Snapshot => Model is null
        ? null
        : new PeaSnapshot(Model.Services.ToDictionary(
            s => s.RefId,
            s => _accumulators.TryGetValue(s.RefId, out var acc) ? acc.ToSnapshot(IsStale(acc)) : ServiceSnapshot.Empty));

    public event EventHandler? Changed;

    public void LoadDocument(CAEXDocument document, MtpSource? source = null, bool isEditorDocument = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        Disarm();

        var result = MtpModelExtractor.Extract(document);
        _accumulators.Clear();
        _routing.Clear();
        _document = document;
        Source = source;
        IsEditorDocument = isEditorDocument;
        _lastWrittenEndpointUrl = null;
        ConnectedEndpointUrl = null;
        EndpointUrlOverride = null;

        if (result.IsOk)
        {
            Model = result.Value;
            ExtractionError = null;
            State = PeaControllerState.Extracted;
        }
        else
        {
            Model = null;
            ExtractionError = result.Error;
            State = PeaControllerState.Idle;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void UnloadDocument()
    {
        Disarm();
        Model = null;
        ExtractionError = null;
        ConnectionError = null;
        NodeResolution = null;
        _accumulators.Clear();
        _routing.Clear();
        _document = null;
        Source = null;
        IsEditorDocument = false;
        _lastWrittenEndpointUrl = null;
        ConnectedEndpointUrl = null;
        EndpointUrlOverride = null;
        State = PeaControllerState.Idle;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public Task<EndpointWriteResult> WriteEndpointToDocumentAsync(
        string elementId, string endpointUrl, CancellationToken ct)
    {
        if (_document is null || Source is null)
            throw new InvalidOperationException("No document is loaded.");

        var writer = _endpointWriters.First(w => w.AppliesTo(Source!));
        return WriteAndRefreshAsync(writer, elementId, endpointUrl, ct);
    }

    private async Task<EndpointWriteResult> WriteAndRefreshAsync(
        IEndpointWriter writer, string elementId, string endpointUrl, CancellationToken ct)
    {
        var result = await writer.WriteAsync(_document!, elementId, endpointUrl, ct);
        _lastWrittenEndpointUrl = endpointUrl;

        var extraction = MtpModelExtractor.Extract(_document!);
        if (extraction.IsOk) Model = extraction.Value;

        Changed?.Invoke(this, EventArgs.Empty);
        return result;
    }

    /// <summary>
    /// Publishes <paramref name="savedManifestPath"/> — whatever the editor last wrote there — back
    /// into the source container named by <paramref name="expectedContainerPath"/>. Deliberately not
    /// gated on an endpoint having been written: the trigger is the save, so any edit the user made
    /// in the editor is publishable. The last URL this controller wrote, if any, is passed through
    /// as the repacker's verification target, and is cleared on a successful repack — once a written
    /// endpoint has been published there is nothing left to assert it against, and holding onto it
    /// would make every later save of an unrelated edit fail against a URL the user never typed.
    /// <para>
    /// <paramref name="expectedContainerPath"/> must be resolved by the caller at the same moment it
    /// looked up provenance for <paramref name="savedManifestPath"/>, and is re-checked here against
    /// <see cref="Source"/> as it stands right now. A modal dialog (the repack confirmation prompt)
    /// pumps the WPF dispatcher and can let a re-entrant document load run to completion while it is
    /// on screen, which would otherwise let this method repack whatever container happens to be
    /// loaded by the time the await resumes — silently rebuilding the wrong file. A mismatch throws
    /// rather than repacking, because repacking the wrong container is exactly the failure being
    /// prevented, not a case to degrade quietly from.
    /// </para>
    /// </summary>
    public async Task<RepackResult> RepackContainerAsync(
        string expectedContainerPath, string savedManifestPath, CancellationToken ct)
    {
        if (Source is not MtpSource.Container container)
            throw new InvalidOperationException("The loaded MTP is not a container.");

        if (!string.Equals(container.Path, expectedContainerPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"The loaded container changed while the repack was pending (expected "
                + $"'{expectedContainerPath}', but '{container.Path}' is loaded now) — refusing to "
                + "repack the wrong file.");

        var result = await _containerRepacker.RepackAsync(
            container.Path, savedManifestPath, _lastWrittenEndpointUrl, ct);
        _lastWrittenEndpointUrl = null;
        Changed?.Invoke(this, EventArgs.Empty);
        return result;
    }

    public async Task ConnectAsync(
        EndpointCandidate endpoint, PluginSettings settings, string sessionName, string applicationName,
        TimeSpan sessionTimeout, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(settings);
        if (Model is null) throw new InvalidOperationException("No document is loaded.");

        State = PeaControllerState.Connecting;
        ConnectionError = null;
        ConnectedEndpointUrl = null;
        Changed?.Invoke(this, EventArgs.Empty);

        var options = BuildOptions(endpoint, settings, sessionName, applicationName, sessionTimeout);
        var connection = _connectionFactory(options);
        _connection = connection;
        connection.StateChanged += OnConnectionStateChanged;

        try
        {
            NodeResolution = await connection.ConnectAsync(Model, ct);
            BuildRouting(Model);

            var nodes = _routing.Keys.ToList();
            if (nodes.Count > 0)
                await connection.SubscribeAsync(nodes, OnValueChanged, ct);

            State = PeaControllerState.Connected;
            ConnectedEndpointUrl = endpoint.Url;
        }
        catch (Exception ex)
        {
            State = PeaControllerState.Faulted;
            ConnectionError = ex.Message;
            await SafeDisposeConnectionAsync();
            Changed?.Invoke(this, EventArgs.Empty);
            throw;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task DisconnectAsync(CancellationToken ct)
    {
        Disarm();
        if (_connection is not null)
        {
            await _connection.DisconnectAsync(ct);
            await SafeDisposeConnectionAsync();
        }

        _accumulators.Clear();
        _routing.Clear();
        NodeResolution = null;
        ConnectedEndpointUrl = null;
        State = Model is null ? PeaControllerState.Idle : PeaControllerState.Extracted;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool CanIssueCommand(string serviceRefId, ServiceCommand cmd)
    {
        if (!IsControlReady(serviceRefId, out var snapshot)) return false;
        return snapshot.CommandEn is { } permissions
            && permissions.Permits(cmd)
            && snapshot.OperationMode.Active == "Operator";
    }

    public bool CanWriteProcedure(string serviceRefId)
    {
        if (!IsControlReady(serviceRefId, out var snapshot)) return false;
        return snapshot.OperationMode.Active == "Operator";
    }

    /// <summary>Arming, connection and staleness only — no operation-mode check. Gating a mode
    /// switch on already being in Operator mode would make it impossible to ever leave Automatic
    /// (design spec §2.2).</summary>
    public bool CanWriteMode(string serviceRefId) => IsControlReady(serviceRefId, out _);

    public async Task WriteCommandAsync(string serviceRefId, ServiceCommand cmd, CancellationToken ct)
    {
        if (!CanIssueCommand(serviceRefId, cmd))
            throw new CommandNotPermittedException(
                $"Command '{cmd}' is not currently permitted for service '{serviceRefId}'.");

        var node = RequireNode(serviceRefId, "CommandOp");
        await _connection!.WriteAsync(node, (uint)cmd, ct);
    }

    public async Task WriteProcedureAsync(string serviceRefId, int procedureId, CancellationToken ct)
    {
        if (!CanWriteProcedure(serviceRefId))
            throw new CommandNotPermittedException(
                $"Procedure selection is not currently permitted for service '{serviceRefId}'.");

        var node = RequireNode(serviceRefId, "ProcedureOp");
        // ProcedureOp is a UInt32 on the PLC (same family as CommandOp below) — writing a plain
        // Int32 Variant gets BadTypeMismatch back from the server.
        await _connection!.WriteAsync(node, (uint)procedureId, ct);
    }

    public async Task WriteOperationModeAsync(string serviceRefId, OperationModeTarget target, CancellationToken ct)
    {
        if (!CanWriteMode(serviceRefId))
            throw new CommandNotPermittedException(
                $"Operation mode cannot currently be written for service '{serviceRefId}'.");

        var variableName = target switch
        {
            OperationModeTarget.Off => "StateOffOp",
            OperationModeTarget.Operator => "StateOpOp",
            OperationModeTarget.Automatic => "StateAutOp",
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };
        var node = RequireNode(serviceRefId, variableName);
        await _connection!.WriteAsync(node, true, ct);
    }

    public async Task WriteSourceModeAsync(string serviceRefId, SourceModeTarget target, CancellationToken ct)
    {
        if (!CanWriteMode(serviceRefId))
            throw new CommandNotPermittedException(
                $"Source mode cannot currently be written for service '{serviceRefId}'.");

        var variableName = target switch
        {
            SourceModeTarget.Internal => "SrcIntOp",
            SourceModeTarget.External => "SrcExtOp",
            _ => throw new ArgumentOutOfRangeException(nameof(target))
        };
        var node = RequireNode(serviceRefId, variableName);
        await _connection!.WriteAsync(node, true, ct);
    }

    public async ValueTask DisposeAsync() => await SafeDisposeConnectionAsync();

    private bool IsControlReady(string serviceRefId, out ServiceSnapshot snapshot)
    {
        snapshot = ServiceSnapshot.Empty;
        if (Armed != ArmedState.Control || State != PeaControllerState.Connected) return false;
        var current = Snapshot;
        if (current is null || !current.ByServiceRefId.TryGetValue(serviceRefId, out var found)) return false;
        snapshot = found;
        return !found.IsStale;
    }

    private NodeRef RequireNode(string serviceRefId, string variableName)
    {
        var service = Model?.Services.FirstOrDefault(s => s.RefId == serviceRefId)
            ?? throw new InvalidOperationException($"No loaded service with RefId '{serviceRefId}'.");
        return service.Nodes.TryGetValue(variableName, out var node)
            ? node
            : throw new CommandNotPermittedException(
                $"Service '{serviceRefId}' does not declare '{variableName}'.");
    }

    /// <summary>A service goes stale only on bad quality (design spec §2.4, revised) — a service can
    /// legitimately sit unchanged for minutes at a time under change-based OPC UA publishing, so no
    /// time window is enforced here. A dead link is caught separately: the SDK's session-level
    /// keep-alive drives <see cref="OnConnectionStateChanged"/> to Faulted, which disarms and blocks
    /// every command regardless of any single service's staleness.</summary>
    private static bool IsStale(Accumulator acc) => acc.LatestQualityBad;

    private void BuildRouting(PeaModel model)
    {
        foreach (var service in model.Services)
        {
            foreach (var (variableName, node) in service.Nodes)
            {
                if (Array.IndexOf(SubscribedServiceVariables, variableName) < 0) continue;
                _routing[node] = new RoutingTarget(service.RefId, variableName);
            }

            foreach (var procedure in service.Procedures)
            {
                if (procedure.Nodes.TryGetValue("WQC", out var wqc))
                    _routing[wqc] = new RoutingTarget(service.RefId, "WQC");
            }
        }
    }

    private void OnValueChanged(NodeRef node, DataValue value)
    {
        if (!_routing.TryGetValue(node, out var target)) return;

        if (!_accumulators.TryGetValue(target.ServiceRefId, out var acc))
            _accumulators[target.ServiceRefId] = acc = new Accumulator();

        acc.LatestQualityBad = StatusCode.IsBad(value.StatusCode);

        switch (target.VariableName)
        {
            case "StateCur":
                acc.StateCur = Convert.ToUInt32(value.Value);
                break;
            case "ProcedureCur":
                acc.ProcedureCur = Convert.ToInt32(value.Value);
                break;
            case "ProcedureReq":
                acc.ProcedureReq = Convert.ToInt32(value.Value);
                break;
            case "StateOffAct":
                acc.OperationOff = Convert.ToBoolean(value.Value);
                break;
            case "StateOpAct":
                acc.OperationOperator = Convert.ToBoolean(value.Value);
                break;
            case "StateAutAct":
                acc.OperationAutomatic = Convert.ToBoolean(value.Value);
                break;
            case "StateChannel":
                acc.OperationChannel = ChannelInfo.From(Convert.ToUInt32(value.Value));
                break;
            case "SrcIntAct":
                acc.SourceInternal = Convert.ToBoolean(value.Value);
                break;
            case "SrcExtAct":
                acc.SourceExternal = Convert.ToBoolean(value.Value);
                break;
            case "SrcChannel":
                acc.SourceChannel = ChannelInfo.From(Convert.ToUInt32(value.Value));
                break;
            case "CommandEn":
                acc.CommandEn = CommandPermissions.From(Convert.ToUInt32(value.Value));
                break;
            // WQC and OSLevel feed only LatestQualityBad above; no display field of their own in
            // this phase (design spec §2.3).
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private PeaConnectionOptions BuildOptions(
        EndpointCandidate endpoint, PluginSettings settings, string sessionName, string applicationName,
        TimeSpan sessionTimeout)
    {
        var identity = settings.Identity switch
        {
            IdentityKind.Anonymous => PeaUserIdentity.Anonymous,
            IdentityKind.UserName => BuildUserNameIdentity(settings, endpoint.Url),
            IdentityKind.Certificate => BuildCertificateIdentity(settings),
            _ => PeaUserIdentity.Anonymous
        };

        return new PeaConnectionOptions(
            EndpointUrl: endpoint.Url,
            SecurityMode: settings.SecurityMode,
            SecurityPolicyUri: settings.SecurityPolicyUri,
            Identity: identity,
            ApplicationName: applicationName,
            SessionName: sessionName,
            SessionTimeout: sessionTimeout,
            InitialConnect: new RetryOptions(
                settings.RetryAttempts, settings.RetryInitialDelay, settings.RetryMaxDelay, settings.RetryAttemptTimeout),
            Subscription: new SubscriptionOptions(
                settings.PublishingInterval, settings.SamplingInterval, settings.QueueSize, settings.DiscardOldest,
                settings.KeepAliveCount, settings.LifetimeCount, settings.ReconnectPeriod),
            Pki: PkiPaths.Default);
    }

    /// <summary>Falls back to Anonymous rather than throwing when nothing is stored — a stale or
    /// cleared credential should not crash a connect attempt; the server's own authentication failure
    /// is the clearer signal (design spec §3).</summary>
    private PeaUserIdentity BuildUserNameIdentity(PluginSettings settings, string endpointUrl)
    {
        var stored = _credentialStoreFactory(endpointUrl).Get();
        return stored is not null
            ? new PeaUserIdentity.UserName(stored.UserName, stored.Password)
            : PeaUserIdentity.Anonymous;
    }

    private static PeaUserIdentity BuildCertificateIdentity(PluginSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.IdentityCertificatePfxPath))
        {
            // Password prompting for a .pfx identity happens in the WPF shell (design spec §2.1) —
            // Core has no UI to prompt with. A PluginSettings-only path with no in-memory password
            // available falls back to Anonymous, same as an unresolvable UserName credential.
            return PeaUserIdentity.Anonymous;
        }

        if (!string.IsNullOrWhiteSpace(settings.IdentityCertificateThumbprint))
        {
            using var store = new System.Security.Cryptography.X509Certificates.X509Store(
                System.Security.Cryptography.X509Certificates.StoreName.My,
                System.Security.Cryptography.X509Certificates.StoreLocation.CurrentUser);
            store.Open(System.Security.Cryptography.X509Certificates.OpenFlags.ReadOnly);
            var found = store.Certificates.Find(
                System.Security.Cryptography.X509Certificates.X509FindType.FindByThumbprint,
                settings.IdentityCertificateThumbprint, validOnly: false);
            if (found.Count > 0) return new PeaUserIdentity.Certificate(found[0]);
        }

        return PeaUserIdentity.Anonymous;
    }

    private void OnConnectionStateChanged(object? sender, ConnectionStateChangedEventArgs e)
    {
        if (e.State is ConnectionState.Reconnecting or ConnectionState.Faulted)
        {
            Disarm();
            State = PeaControllerState.Faulted;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task SafeDisposeConnectionAsync()
    {
        if (_connection is null) return;
        var connection = _connection;
        _connection = null;
        connection.StateChanged -= OnConnectionStateChanged;
        await connection.DisposeAsync();
    }

    private sealed class NullCredentialStore : ICredentialStore
    {
        public StoredCredential? Get() => null;
        public void Set(StoredCredential credential) { }
        public void Clear() { }
    }

    private sealed record RoutingTarget(string ServiceRefId, string VariableName);

    private sealed class Accumulator
    {
        public uint? StateCur;
        public int? ProcedureCur;
        public int? ProcedureReq;
        public bool LatestQualityBad;
        public bool? OperationOff, OperationOperator, OperationAutomatic;
        public ChannelInfo? OperationChannel;
        public bool? SourceInternal, SourceExternal;
        public ChannelInfo? SourceChannel;
        public CommandPermissions? CommandEn;

        public ServiceSnapshot ToSnapshot(bool isStale) => new(
            StateCur is { } s ? ServiceStateInfo.From(s) : null,
            new ProcedureSnapshot(ProcedureCur, ProcedureReq),
            new ModeSnapshot(
                DeriveActive(OperationOff, "Off", OperationOperator, "Operator", OperationAutomatic, "Automatic"),
                OperationChannel),
            new ModeSnapshot(
                DeriveActive(SourceInternal, "Int", SourceExternal, "Ext", null, null),
                SourceChannel),
            isStale,
            CommandEn);

        /// <summary>Exactly one true flag names the active mode; zero or more than one is unknown —
        /// a PEA violating its own invariant is shown as unknown, never guessed.</summary>
        private static string? DeriveActive(bool? a, string aName, bool? b, string bName, bool? c, string? cName)
        {
            var trueCount = 0;
            string? active = null;

            if (a == true) { trueCount++; active = aName; }
            if (b == true) { trueCount++; active = bName; }
            if (c == true) { trueCount++; active = cName; }

            return trueCount == 1 ? active : null;
        }
    }
}
