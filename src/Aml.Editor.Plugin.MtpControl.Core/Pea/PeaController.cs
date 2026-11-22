using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Containers;
using Aml.Editor.Plugin.MtpControl.Core.Credentials;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Engine.CAEX;
using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.Core.Pea;

/// <summary>
/// Owns one PEA's document lifecycle and, once connected, its live read-only state.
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

    /// <summary>Creates the controller.</summary>
    /// <param name="connectionFactory">
    /// Builds the OPC UA connection from resolved options. Tests pass a fake; leaving it null
    /// makes any connect attempt throw rather than silently doing nothing.
    /// </param>
    /// <param name="credentialStoreFactory">
    /// Builds the credential store for a target name. Defaults to one that stores nothing.
    /// </param>
    /// <param name="initialArmedState">What to arm as at construction; Monitor by default.</param>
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

    /// <summary>Where the controller is in its lifecycle.</summary>
    public PeaControllerState State { get; private set; } = PeaControllerState.Idle;

    /// <summary>The extracted PEA, or null when no document is loaded.</summary>
    public PeaModel? Model { get; private set; }

    /// <summary>Where the loaded document came from, which selects the write-back strategy.</summary>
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
    /// <param name="refId">The service's reference id.</param>
    /// <returns>The CAEX element, or null when the document no longer contains it.</returns>
    public InternalElementType? TryGetServiceElement(string refId)
    {
        if (_document is null || Model is null) return null;

        var service = Model.Services.FirstOrDefault(s => s.RefId == refId);
        return service is null ? null : ServiceElementLocator.Find(_document, service.ElementId);
    }

    /// <summary>Whether the panel may write to the PEA. Drops back to Monitor on any disconnect.</summary>
    public ArmedState Armed { get; private set; }

    /// <summary>Throws unless a connection is live — arming with nothing connected is meaningless.</summary>
    /// <exception cref="InvalidOperationException">Nothing is connected.</exception>
    public void Arm()
    {
        if (State != PeaControllerState.Connected)
            throw new InvalidOperationException("Cannot arm without a live connection.");
        Armed = ArmedState.Control;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Always allowed; a no-op if already Monitor.</summary>
    /// <returns>Nothing; the controller returns to Monitor.</returns>
    public void Disarm()
    {
        if (Armed == ArmedState.Monitor) return;
        Armed = ArmedState.Monitor;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The OPC UA endpoints the loaded MTP declares. Empty when no document is loaded.</summary>
    public IReadOnlyList<EndpointCandidate> EndpointCandidates => Model?.EndpointCandidates ?? [];

    /// <summary>
    /// Set when the loaded document could not be read: it is not an MTP, or its version is refused — then this
    /// is <see cref="MtpVersionInfo.RefusalReason"/>.
    /// </summary>
    public string? ExtractionError { get; private set; }

    /// <summary>
    /// What version detection decided for the loaded document — on success and on refusal alike, so a refused file
    /// can still say what it declared and why. Null only when no document is loaded.
    /// </summary>
    public MtpVersionInfo? VersionInfo { get; private set; }

    /// <summary>
    /// Whether the loaded document is an MTP at all — has a <c>ModuleTypePackage</c> element. Distinguishes a refused
    /// MTP version (a version question the panel shows as such) from a document that is no MTP, whose
    /// <see cref="VersionInfo"/> is refused too but has no version to talk about.
    /// </summary>
    public bool IsMtp { get; private set; }

    /// <summary>
    /// The version the user forced with <see cref="ForceVersion"/>, or null for automatic detection. Per document
    /// and never persisted: every <see cref="LoadDocument"/> starts on automatic.
    /// </summary>
    public MtpVersion? ForcedVersion { get; private set; }

    /// <summary>
    /// Raised once per <see cref="LoadDocument"/> whose document is an MTP whose version is refused, after the
    /// <see cref="Changed"/> that put the controller into its refused state. Not raised by
    /// <see cref="ForceVersion"/>, even when returning to automatic refuses the file again — the user has already
    /// been told — and not for a document that is no MTP at all, which is an extraction error, not a version
    /// question. Whether to show anything is the view's decision.
    /// </summary>
    public event EventHandler<MtpVersionInfo>? VersionRefused;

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

    /// <summary>Raised whenever any observable property may have moved, so a panel can refresh.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Loads and extracts a document, replacing whatever was loaded before. Does not connect.
    /// </summary>
    /// <param name="document">The CAEX document to extract a PEA from.</param>
    /// <param name="source">Where it came from, which selects the endpoint write-back strategy.</param>
    /// <param name="isEditorDocument">
    /// True when <paramref name="document"/> is the editor's own live instance, which is what makes
    /// selecting a service in the editor's AML tree possible.
    /// </param>
    public void LoadDocument(CAEXDocument document, MtpSource? source = null, bool isEditorDocument = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        Disarm();

        var loaded = MtpLoader.Load(document);
        _accumulators.Clear();
        _routing.Clear();
        _document = document;
        Source = source;
        IsEditorDocument = isEditorDocument;
        _lastWrittenEndpointUrl = null;
        ConnectedEndpointUrl = null;
        EndpointUrlOverride = null;
        ForcedVersion = null;
        IsMtp = MtpModelExtractor.FindModuleTypePackage(document) is not null;

        Apply(loaded);
        Changed?.Invoke(this, EventArgs.Empty);

        if (loaded.Version.IsRefused && IsMtp)
            VersionRefused?.Invoke(this, loaded.Version);
    }

    /// <summary>
    /// Re-reads the loaded document as <paramref name="version"/>, or with automatic detection when it is null.
    /// Only while nothing is connected or connecting: a live connection is never disturbed, and its nodes were
    /// bound against the model this would replace. Never raises <see cref="VersionRefused"/>.
    /// </summary>
    /// <param name="version">The version to read the document as; null returns to automatic detection.</param>
    /// <exception cref="InvalidOperationException">
    /// No document is loaded; a connection is live or being made; or <paramref name="version"/> is not null and
    /// the document declares a version that can never be forced (<see cref="MtpVersionInfo.CanForce"/>).
    /// </exception>
    public void ForceVersion(MtpVersion? version)
    {
        if (_document is null || VersionInfo is null)
            throw new InvalidOperationException("No document is loaded.");

        if (State is PeaControllerState.Connecting or PeaControllerState.Connected)
            throw new InvalidOperationException("Disconnect before changing the MTP version the file is read as.");

        if (version is not null && !VersionInfo.CanForce)
            throw new InvalidOperationException(
                $"This MTP declares a version that cannot be overridden: {VersionInfo.RefusalReason}");

        if (version == ForcedVersion) return;

        Disarm();
        _accumulators.Clear();
        _routing.Clear();
        NodeResolution = null;
        ConnectionError = null;
        ForcedVersion = version;

        Apply(MtpLoader.Load(_document, version));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Takes a load result as the controller's model, error, version and state.</summary>
    private void Apply(MtpLoadResult loaded)
    {
        VersionInfo = loaded.Version;

        if (loaded.Extraction.IsOk)
        {
            Model = loaded.Extraction.Value;
            ExtractionError = null;
            State = PeaControllerState.Extracted;
        }
        else
        {
            Model = null;
            ExtractionError = loaded.Extraction.Error;
            State = PeaControllerState.Idle;
        }
    }

    /// <summary>Drops the loaded document and returns to <see cref="PeaControllerState.Idle"/>.</summary>
    public void UnloadDocument()
    {
        Disarm();
        Model = null;
        ExtractionError = null;
        VersionInfo = null;
        ForcedVersion = null;
        IsMtp = false;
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

    /// <summary>
    /// Writes an endpoint URL back into the loaded document, using whichever writer matches
    /// where the document came from.
    /// </summary>
    /// <param name="elementId">The element whose endpoint URL is being replaced.</param>
    /// <param name="endpointUrl">The new URL.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>Whether the edit alone suffices, or a Repack is still needed.</returns>
    /// <exception cref="InvalidOperationException">No document is loaded.</exception>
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

        // Re-read as the version in use, so a forced version survives the write.
        var extraction = MtpLoader.Load(_document!, ForcedVersion).Extraction;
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
    /// <param name="expectedContainerPath">
    /// The container the caller believes is loaded. Checked against the real one, so a repack can
    /// never hit a different file than the caller meant.
    /// </param>
    /// <param name="savedManifestPath">The edited AML to pack back in as the manifest.</param>
    /// <param name="ct">Cancels the repack.</param>
    /// <returns>The verified endpoint and where the original was backed up.</returns>
    /// <exception cref="InvalidOperationException">The loaded MTP is not a container, or is a different one.</exception>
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

    /// <summary>
    /// Connects to the PEA and starts the subscription that feeds the panel. Arming state is
    /// untouched by a successful connect — the panel starts in Monitor and must be armed explicitly.
    /// </summary>
    /// <param name="endpoint">Which of the MTP's declared endpoints to connect to.</param>
    /// <param name="settings">Security, identity, subscription and retry settings.</param>
    /// <param name="sessionName">Session name to present to the server.</param>
    /// <param name="applicationName">Application name to present to the server.</param>
    /// <param name="sessionTimeout">How long the server should keep the session without contact.</param>
    /// <param name="ct">Cancels the attempt, including its retry schedule.</param>
    /// <returns>A task that completes once connected, or faulted with the reason.</returns>
    /// <exception cref="InvalidOperationException">No document is loaded.</exception>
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

    /// <summary>Disconnects and returns to Monitor, so an armed panel is never left armed.</summary>
    /// <param name="ct">Cancels the disconnect.</param>
    /// <returns>A task that completes once the session is closed.</returns>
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

    /// <summary>
    /// Whether a command may be offered: armed for control, connected, in the state machine's
    /// scope, and permitted by the PEA's own live <c>CommandEn</c> mask.
    /// </summary>
    /// <param name="serviceRefId">Which service.</param>
    /// <param name="cmd">Which command.</param>
    /// <returns>True only when every gate agrees.</returns>
    public bool CanIssueCommand(string serviceRefId, ServiceCommand cmd)
    {
        if (!IsControlReady(serviceRefId, out var snapshot)) return false;
        return snapshot.CommandEn is { } permissions
            && permissions.Permits(cmd)
            && snapshot.OperationMode.Active == "Operator";
    }

    /// <summary>Whether a procedure change may be offered for this service.</summary>
    /// <param name="serviceRefId">Which service.</param>
    /// <returns>True when armed for control and the service is ready for a write.</returns>
    public bool CanWriteProcedure(string serviceRefId)
    {
        if (!IsControlReady(serviceRefId, out var snapshot)) return false;
        return snapshot.OperationMode.Active == "Operator";
    }

    /// <summary>Arming, connection and staleness only — no operation-mode check. Gating a mode
    /// switch on already being in Operator mode would make it impossible to ever leave Automatic
    /// (design spec §2.2).</summary>
    /// <param name="serviceRefId">Which service.</param>
    /// <returns>True when armed for control and the service is ready for a write.</returns>
    public bool CanWriteMode(string serviceRefId) => IsControlReady(serviceRefId, out _);

    /// <summary>Issues a command to a service, re-checking every gate before it writes.</summary>
    /// <param name="serviceRefId">Which service.</param>
    /// <param name="cmd">The command to write to <c>CommandOp</c>.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>A task that completes when the server has accepted the write.</returns>
    public async Task WriteCommandAsync(string serviceRefId, ServiceCommand cmd, CancellationToken ct)
    {
        if (!CanIssueCommand(serviceRefId, cmd))
            throw new CommandNotPermittedException(
                $"Command '{cmd}' is not currently permitted for service '{serviceRefId}'.");

        var node = RequireNode(serviceRefId, "CommandOp");
        await _connection!.WriteAsync(node, (uint)cmd, ct);
    }

    /// <summary>Requests a different procedure for a service.</summary>
    /// <param name="serviceRefId">Which service.</param>
    /// <param name="procedureId">The procedure to request.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>A task that completes when the server has accepted the write.</returns>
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

    /// <summary>Switches a service's operation mode.</summary>
    /// <param name="serviceRefId">Which service.</param>
    /// <param name="target">Which Op flag to write.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>A task that completes when the server has accepted the write.</returns>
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

    /// <summary>Switches a service's source mode.</summary>
    /// <param name="serviceRefId">Which service.</param>
    /// <param name="target">Which Op flag to write.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>A task that completes when the server has accepted the write.</returns>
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

    /// <summary>Disposes the underlying connection, if one is live.</summary>
    /// <returns>A task that completes once the connection is disposed.</returns>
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
