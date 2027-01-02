using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Credentials;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Credentials;
using Aml.Editor.Plugin.MtpControl.Trust;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>
/// Dispatcher-marshaled projection of <see cref="PeaController"/> — no decoding logic of its own
/// (design spec §2.5). This is the one place in the whole plugin that touches the UI thread from
/// a callback that might not already be on it.
/// </summary>
public sealed class PeaPanelViewModel : ViewModelBase
{
    private readonly Dispatcher _dispatcher;
    private readonly PeaController _controller;

    /// <summary>Resolves a semantic brush key against the panel's own resource scope. Handed down
    /// to every <see cref="StateBoxViewModel"/>, which cannot use
    /// <c>Application.Current.TryFindResource</c> — <see cref="Theming.StatusBrushes"/> lives in
    /// <c>PluginView.Resources</c> and the application cannot see it.</summary>
    private readonly Func<string, Brush?> _resolveBrush;

    private string _statusText = "No document loaded.";
    private string? _errorText;
    private EndpointCandidate? _selectedEndpoint;
    private ServiceRowViewModel? _expandedService;
    private ServiceDetailViewModel? _expandedDetail;
    private readonly IPluginSettingsStore<PluginSettings> _settingsStore;

    private string _sessionName = "Aml.Editor.Plugin.MtpControl";
    private string _applicationName = "Aml.Editor.Plugin.MtpControl";
    private int _sessionTimeoutSeconds = 60;

    /// <summary>The AML path the controller's current document was loaded from, or null when no
    /// document is loaded. Only <see cref="OnDocumentPathChangedSafeAsync"/> writes it, and only
    /// for a load it actually performed — it is the memory that lets the duplicate
    /// <c>ChangeAMLFilePath</c> call the host makes per open be recognised and skipped.</summary>
    private string? _loadedAmlPath;

    /// <summary>
    /// The document path the non-container notice has already been raised for. Compared against the
    /// current document in <see cref="RaiseNonContainerNoticeIfNeeded"/>, and **never cleared** —
    /// that comparison alone is the whole dedup, which is what makes it immune to the order the host
    /// fires its callbacks in.
    /// <para>
    /// Both earlier attempts at this coupled the memory to a lifecycle event and both produced two
    /// dialogs for one Ctrl+O, because the host loads a single document *twice* per open and can
    /// interleave other callbacks between those two loads: clearing on load wiped it on the second
    /// load of the same file, and clearing on close wiped it when the editor raised
    /// <c>DocumentUnLoaded</c> for the outgoing document mid-swap (which is why the bug only showed
    /// when a document was already open). Any reset keyed on a lifecycle event has the same flaw —
    /// do not reintroduce one.
    /// </para>
    /// <para>
    /// Consequence, accepted deliberately: closing a document and reopening the same path in one
    /// session does not show the notice again. Switching to a different document and back does,
    /// since the path then differs. The notice is advisory and has its own off switch, so showing it
    /// once too few beats showing it twice.
    /// </para>
    /// </summary>
    private string? _noticeShownForPath;

    /// <summary>Memoized "why can this row not be shown in the tree" verdicts, keyed by
    /// <c>RefId</c>. The verdict is a fact about the *document* — whether it is the editor's live
    /// instance and whether it still contains the service's element — so it can only change when
    /// the document does, and the memo is cleared exactly there
    /// (<see cref="OnDocumentPathChangedSafeAsync"/> on a real load,
    /// <see cref="OnDocumentClosedSafeAsync"/> on a close). Computing it fresh would run a full
    /// <c>InstanceHierarchy</c>/<c>Descendants</c> scan per row on every panel refresh, and
    /// <see cref="Refresh"/> runs once per monitored-item value change on the UI thread, back-pressuring
    /// the OPC UA callback thread through its blocking <c>Dispatcher.Invoke</c>.</summary>
    private readonly Dictionary<string, string?> _selectInTreeReasonMemo = new();

    /// <summary>The controller state as of the previous <see cref="UpdateServiceRows"/> call, kept
    /// only to detect the Connected → not-Connected edge (see its use there). Null before the
    /// first <see cref="Refresh"/>, which never reads as "was Connected."</summary>
    private PeaControllerState? _previousConnectionState;

    /// <summary>Set by the controller's <see cref="PeaController.VersionRefused"/> while
    /// <see cref="PeaController.LoadDocument"/> runs, and turned into <see cref="VersionRefused"/> — with the
    /// path, which the controller does not know — once the load has finished.</summary>
    private MtpVersionInfo? _refusedOnThisLoad;

    /// <summary>Creates the panel's view model.</summary>
    /// <param name="dispatcher">The UI dispatcher every SDK-thread callback is marshalled onto.</param>
    /// <param name="resolveBrush">Looks a resource key up in the owning view's scope. Optional
    /// only so the type stays constructible in isolation; the panel always supplies it.</param>
    public PeaPanelViewModel(Dispatcher dispatcher, Func<string, Brush?>? resolveBrush = null)
    {
        _dispatcher = dispatcher;
        _resolveBrush = resolveBrush ?? (key => Application.Current?.TryFindResource(key) as Brush);

        var settingsPath = SettingsPath.InRoamingAppData("Aml.Editor.Plugin.MtpControl");
        _settingsStore = new JsonSettingsStore<PluginSettings>(settingsPath);

        _controller = new PeaController(
            options => new PeaConnection(options, new WpfCertificateTrustDecider(dispatcher)),
            credentialStoreFactory: url => new WindowsCredentialManagerStore(CredentialTarget.For(url)));
        _controller.Changed += (_, _) => _dispatcher.Invoke(Refresh);
        _controller.VersionRefused += (_, info) => _refusedOnThisLoad = info;

        ConnectionCommand = new AsyncRelayCommand(
            RunConnectionActionAsync, () => CanRunConnectionAction, ex => ErrorText = ex.Message);
        ArmCommand = new RelayCommand(_controller.Arm, () => _controller.State == PeaControllerState.Connected && !IsArmed);
        DisarmCommand = new RelayCommand(_controller.Disarm, () => IsArmed);
        ForceVersionCommand = new RelayCommand<MtpVersion?>(ForceVersion, _ => VersionFlair.IsMenuEnabled);

        Refresh();
    }

    /// <summary>The OPC UA endpoints the loaded MTP declares.</summary>
    public ObservableCollection<EndpointCandidate> AvailableEndpoints { get; } = [];

    /// <summary>One row per service in the loaded MTP.</summary>
    public ObservableCollection<ServiceRowViewModel> Services { get; } = [];

    /// <summary>Which endpoint Connect will use. Auto-selected when the MTP declares only one.</summary>
    public EndpointCandidate? SelectedEndpoint
    {
        get => _selectedEndpoint;
        set
        {
            if (!SetField(ref _selectedEndpoint, value)) return;
            ConnectionCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(EndpointUrlText));
        }
    }

    /// <summary>Single-expand: setting this collapses whichever row was open. Holding one field
    /// rather than two is also what fixes the known-gaps.md item where the selected row survived its
    /// own service disappearing from the model.</summary>
    public ServiceRowViewModel? ExpandedService
    {
        get => _expandedService;
        private set
        {
            if (ReferenceEquals(_expandedService, value)) return;
            if (_expandedService is { } previous) previous.IsExpanded = false;
            _expandedService = value;
            if (value is { } next) next.IsExpanded = true;
            OnPropertyChanged();
            UpdateExpandedDetail();
        }
    }

    /// <summary>The open detail pane, or null when no row is expanded.</summary>
    public ServiceDetailViewModel? ExpandedDetail
    {
        get => _expandedDetail;
        private set => SetField(ref _expandedDetail, value);
    }

    /// <summary>Raised only when the user clicks a row, never on a refresh — see spec §6.4.</summary>
    public event EventHandler<string>? ExpandRequested;

    /// <summary>Raised when a row asks for its service to be shown in the editor's tree; the
    /// payload is the row's RefId. <see cref="Views.PluginView"/> owns the contract's
    /// <c>ISupportsSelection</c> event — the panel deliberately knows nothing about it.</summary>
    public event EventHandler<string>? SelectInTreeRequested;

    /// <summary>Raised when a loaded document is a valid MTP that this plugin did not extract, and
    /// therefore cannot repack. Handled in <c>PluginView</c> so MessageBox stays out of the view
    /// model, matching <see cref="ExpandRequested"/> and <see cref="SelectInTreeRequested"/>.</summary>
    public event EventHandler? NonContainerMtpLoaded;

    /// <summary>The single decision point for the advisory notice. Safe to call repeatedly and from
    /// any route — it raises the event at most once per loaded document.</summary>
    public void RaiseNonContainerNoticeIfNeeded()
    {
        if (_controller.Source is not MtpSource.EditorDocument editorDocument) return;
        if (_controller.Model is null) return;   // not an MTP at all — nothing to advise about
        if (_noticeShownForPath == editorDocument.Path) return;
        if (!_settingsStore.Load().WarnWhenMtpNotOpenedAsContainer) return;

        _noticeShownForPath = editorDocument.Path;
        NonContainerMtpLoaded?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Raised after a load whose document is an MTP whose version is refused, with the document's path. Raised
    /// for every such load — the host loads each document twice per open — so deciding whether this was an
    /// explicit open that deserves the info box is <c>PluginView</c>'s job, which is also where MessageBox stays.
    /// Never raised by <see cref="ForceVersionCommand"/>.
    /// </summary>
    public event EventHandler<MtpVersionRefusedEventArgs>? VersionRefused;

    /// <summary>The footer's version flair: label, tone, tooltip and menu state, projected in Core.</summary>
    public MtpVersionFlair VersionFlair => MtpVersionFlairProjection.Project(
        _controller.VersionInfo,
        _controller.IsMtp,
        isConnected: _controller.State is PeaControllerState.Connected or PeaControllerState.Connecting);

    /// <summary>Re-reads the loaded document as the version in the parameter, or on automatic for null.
    /// Enabled only while the flair's menu is (never while connected).</summary>
    public RelayCommand<MtpVersion?> ForceVersionCommand { get; }

    /// <summary>Which version-menu entry carries the check mark.</summary>
    public bool IsVersionAuto => VersionFlair.ForcedVersion is null;

    /// <summary>Whether MTP 1.1 is forced.</summary>
    public bool IsVersionForced11 => VersionFlair.ForcedVersion == MtpVersion.Mtp11;

    /// <summary>Whether MTP 2.0 is forced.</summary>
    public bool IsVersionForced20 => VersionFlair.ForcedVersion == MtpVersion.Mtp20;

    /// <summary>
    /// A refused MTP version — the flair (and, on an explicit open, the info box) says so, so the red error
    /// strip stays empty for it (design note <i>MTP Version Support</i> §3). A document that is no MTP at all
    /// keeps its error line: it has no flair to explain it.
    /// </summary>
    private bool IsVersionRefusal => _controller.IsMtp && _controller.VersionInfo is { IsRefused: true };

    private void ForceVersion(MtpVersion? version)
    {
        try
        {
            _controller.ForceVersion(version);
            // The candidates may have changed with the profile; a selection from the previous reading must not
            // survive into this one, exactly as on a new load.
            SelectedEndpoint = null;
        }
        catch (InvalidOperationException ex)
        {
            ErrorText = ex.Message;
        }
    }

    /// <summary>Read fresh on every click, exactly as <see cref="ConfirmDisruptiveCommand"/> reads
    /// its own setting, so the Settings checkbox takes effect the moment Save is pressed.</summary>
    public bool SelectInTreeOnDoubleClick => _settingsStore.Load().SelectInTreeOnDoubleClick;

    /// <summary>Finds the CAEX element a service was extracted from.</summary>
    /// <param name="refId">The service's reference id.</param>
    /// <returns>The element, or null when the document no longer contains it.</returns>
    public InternalElementType? TryGetServiceElement(string refId) =>
        _controller.TryGetServiceElement(refId);

    private void SelectInTree(ServiceRowViewModel row) =>
        SelectInTreeRequested?.Invoke(this, row.RefId);

    /// <summary>The availability verdict behind the row's command and its tooltip. Memoized per
    /// <c>RefId</c> in <see cref="_selectInTreeReasonMemo"/>: the answer can only change when the
    /// document changes, whereas this is asked on every <see cref="Refresh"/> — once per PLC value
    /// tick — by both <c>CanExecute</c> and the property getter. The resolve on the *click* path
    /// (<see cref="TryGetServiceElement"/>) stays un-memoized: spec §3 requires it to run against
    /// the document as it stands at that moment.</summary>
    private string? SelectInTreeUnavailableReason(ServiceRowViewModel row)
    {
        if (_selectInTreeReasonMemo.TryGetValue(row.RefId, out var memoized)) return memoized;

        var reason = !_controller.IsEditorDocument
            ? "The editor is not showing this document, so its tree cannot be pointed at it."
            : _controller.TryGetServiceElement(row.RefId) is null
                ? "This service's element is not in the document the editor has open."
                : null;

        _selectInTreeReasonMemo[row.RefId] = reason;
        return reason;
    }

    /// <summary>Bound to the row's click. Clicking the open row closes it.</summary>
    public void ToggleExpanded(ServiceRowViewModel row)
    {
        var opening = !ReferenceEquals(ExpandedService, row);
        ExpandedService = opening ? row : null;
        if (opening) ExpandRequested?.Invoke(this, row.RefId);
    }

    /// <summary>The connection status line shown in the panel header.</summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    /// <summary>The error currently on show, or null when there is none.</summary>
    public string? ErrorText
    {
        get => _errorText;
        private set => SetField(ref _errorText, value);
    }

    /// <summary>Session-scoped Connect parameters (design spec §1.1) — edited only via the Settings
    /// window's Connection tab; <see cref="ConnectAsync"/> uses these instead of hardcoded values.</summary>
    public string SessionName { get => _sessionName; set => SetField(ref _sessionName, value); }
    /// <summary>The application name presented to the server.</summary>
    public string ApplicationName { get => _applicationName; set => SetField(ref _applicationName, value); }
    /// <summary>How long the server should keep the session alive without contact.</summary>
    public int SessionTimeoutSeconds { get => _sessionTimeoutSeconds; set => SetField(ref _sessionTimeoutSeconds, value); }

    /// <summary>Session-scoped override of the MTP's declared endpoint URL, edited via the Settings
    /// window's Connection tab. The value itself lives on <see cref="PeaController"/> so that it is
    /// cleared with the rest of the per-document state when the document changes; this is the
    /// binding surface over it.</summary>
    public string? EndpointUrlOverride
    {
        get => _controller.EndpointUrlOverride;
        set
        {
            if (_controller.EndpointUrlOverride == value) return;
            _controller.EndpointUrlOverride = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EndpointUrlText));
        }
    }

    /// <summary>The header's single primary button (spec §2.1) — Connect, Disconnect or Retry
    /// depending on <see cref="PeaController.State"/>.</summary>
    public AsyncRelayCommand ConnectionCommand { get; }

    /// <summary>Spec §7: an MTP that declares no OPC UA server gets no connect button at all,
    /// rather than a disabled one inviting a click that can never work.</summary>
    public bool ShowConnectionButton =>
        !(_controller.State == PeaControllerState.Extracted && _controller.EndpointCandidates.Count == 0);

    /// <summary>The connection button's caption for the current state.</summary>
    public string ConnectionButtonText => _controller.State switch
    {
        PeaControllerState.Connected => "Disconnect",
        PeaControllerState.Connecting => "Connecting…",
        PeaControllerState.Faulted => "Retry",
        _ => "Connect",
    };

    /// <summary>Header dot and mode bar both key off this rather than re-deriving the controller
    /// state through a converter.</summary>
    public PeaControllerState ConnectionState => _controller.State;

    /// <summary>The module name from the MTP, or a placeholder for the states that have no
    /// document (spec §7). Never empty — the header must keep its height across every state.</summary>
    public string ModuleName => string.IsNullOrWhiteSpace(_controller.Model?.ModuleName)
        ? (_controller.Model is null ? "No document" : "MTP Control")
        : _controller.Model!.ModuleName!;

    /// <summary>The endpoint actually in play: the connected URL while connected, otherwise the
    /// session-effective candidate. Not re-derived in the view, so the header can never disagree
    /// with what Connect used.</summary>
    public string EndpointUrlText =>
        _controller.ConnectedEndpointUrl ?? CurrentEndpoint?.Url ?? "—";

    /// <summary>Whether the panel is armed for control, so commands are permitted.</summary>
    public bool IsArmed => _controller.Armed == ArmedState.Control;

    /// <summary>Connected but not armed — the Monitor half of the mode bar. Deliberately false
    /// while disconnected: neither bar belongs on a panel with nothing to command.</summary>
    public bool IsMonitoring =>
        _controller.State == PeaControllerState.Connected && _controller.Armed != ArmedState.Control;

    /// <summary>How many services were found, worded for the header.</summary>
    public string ServiceCountText => Services.Count switch
    {
        0 => "No services",
        1 => "1 service",
        var n => $"{n} services",
    };

    /// <summary>What the list region says when it has no rows (spec §7). The error detail itself
    /// stays in <see cref="ErrorText"/>.</summary>
    /// <summary>Spec §7: the Idle body offers a way in, rather than only describing one.</summary>
    public bool ShowOpenMtpLink => _controller.State == PeaControllerState.Idle;

    /// <summary>
    /// Spec §7: a certificate-related failure gets a link to the Certificate Manager, because it
    /// is the one connection failure the operator can resolve from inside this plugin. Matched on
    /// the message rather than an exception type: <see cref="PeaController.ConnectionError"/> is
    /// already a flattened string by the time it reaches here, and the OPC UA stack reports
    /// <c>BadCertificate*</c> status codes that never pass through
    /// <see cref="CertificateRejectedException"/> at all.
    /// </summary>
    public bool ShowCertificateManagerLink =>
        _controller.State == PeaControllerState.Faulted &&
        ErrorText is { } message &&
        message.Contains("certificate", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether the last connect attempt failed. Connect can be retried.</summary>
    public bool IsFaulted => _controller.State == PeaControllerState.Faulted;

    /// <summary>What to show when there are no service rows yet.</summary>
    public string EmptyStateText => _controller.State switch
    {
        PeaControllerState.Idle when IsVersionRefusal && _controller.VersionInfo!.CanForce =>
            "This MTP does not say which version it is. Choose one from the version flair below.",
        PeaControllerState.Idle when IsVersionRefusal => "This MTP's version is not supported.",
        PeaControllerState.Idle => "Open an MTP or AMLX file to see its services.",
        PeaControllerState.Extracted or PeaControllerState.Connected
            when _controller.Model?.NoServicesReason is { } reason => reason,
        PeaControllerState.Extracted when _controller.EndpointCandidates.Count == 0 =>
            "This MTP declares no OPC UA server.",
        PeaControllerState.Extracted => "Disconnected. Connect to see live service state.",
        PeaControllerState.Connecting => "Connecting…",
        PeaControllerState.Connected => "Connected. This PEA exposes no services.",
        PeaControllerState.Faulted => "Connection failed.",
        _ => string.Empty,
    };

    /// <summary>The controller behind this panel, for the view's own command wiring.</summary>
    public PeaController Controller => _controller;

    /// <summary>The MTP's actual declared endpoint, with no session override applied — the correct
    /// baseline for "does this differ from what the document declares" comparisons (e.g. the
    /// Settings window's Apply-to-MTP gating). <see cref="CurrentEndpoint"/> is the session-effective
    /// value (declared + override); the two must not be conflated, or a caller-visible edit that
    /// matches an already-active override reads as "no change."</summary>
    public EndpointCandidate? DeclaredEndpoint =>
        _controller.EndpointCandidates.Count == 1 ? _controller.EndpointCandidates[0] : SelectedEndpoint;

    /// <summary>The endpoint in effect, which may be a session override of what the MTP declares.</summary>
    public EndpointCandidate? CurrentEndpoint
    {
        get
        {
            var endpoint = DeclaredEndpoint;
            if (endpoint is null) return null;
            return EndpointUrlOverride is not null ? endpoint with { Url = EndpointUrlOverride } : endpoint;
        }
    }

    /// <summary>Arms the panel for control. Enabled only while connected.</summary>
    public RelayCommand ArmCommand { get; private set; } = null!;

    /// <summary>Returns the panel to read-only monitoring.</summary>
    public RelayCommand DisarmCommand { get; private set; } = null!;

    private bool CanConnect =>
        _controller.State == PeaControllerState.Extracted
        && _controller.EndpointCandidates.Count > 0
        && (_controller.EndpointCandidates.Count == 1 || SelectedEndpoint is not null);

    /// <summary>Retry is enabled from <c>Faulted</c> even though <see cref="CanConnect"/> is not:
    /// the controller only leaves <c>Faulted</c> via <c>DisconnectAsync</c>, which
    /// <see cref="RunConnectionActionAsync"/> does first.</summary>
    private bool CanRunConnectionAction => _controller.State switch
    {
        PeaControllerState.Connected => true,
        PeaControllerState.Faulted => HasConnectableEndpoint,
        PeaControllerState.Extracted => CanConnect,
        _ => false,
    };

    private bool HasConnectableEndpoint =>
        _controller.EndpointCandidates.Count > 0
        && (_controller.EndpointCandidates.Count == 1 || SelectedEndpoint is not null);

    private async Task RunConnectionActionAsync()
    {
        if (_controller.State == PeaControllerState.Connected)
        {
            await _controller.DisconnectAsync(CancellationToken.None);
            return;
        }

        // Faulted keeps the failed session's remains; disconnecting is what returns the controller
        // to Extracted, which is the only state ConnectAsync accepts.
        if (_controller.State == PeaControllerState.Faulted)
            await _controller.DisconnectAsync(CancellationToken.None);

        await ConnectAsync();
    }

    /// <summary>Called from <see cref="Views.PluginView.ChangeAMLFilePath"/>. Fire-and-forget by design
    /// — the editor's own call must not block (mirrors MtpVerification's ActivateSafeAsync).
    /// <paramref name="liveDocument"/> is the editor's own <see cref="CAEXDocument"/> instance when
    /// the host provided one via <c>DocumentLoaded</c> — using it instead of re-parsing from disk is
    /// what makes an "Apply to MTP" edit an ordinary editor edit with a dirty flag and undo (parent
    /// design spec §6.1 "one document, not two"). Falls back to <c>LoadFromFile</c> when null (a
    /// host that never calls <c>DocumentLoaded</c>).</summary>
    public void OnDocumentPathChanged(string amlFilePath, MtpSource source, CAEXDocument? liveDocument) =>
        _ = OnDocumentPathChangedSafeAsync(amlFilePath, source, liveDocument);

    /// <summary>Called from <see cref="Views.PluginView.DocumentUnLoaded"/>.</summary>
    public void OnDocumentClosed() => _ = OnDocumentClosedSafeAsync();

    private async Task OnDocumentPathChangedSafeAsync(string amlFilePath, MtpSource source, CAEXDocument? liveDocument)
    {
        try
        {
            // The host calls ChangeAMLFilePath *twice* per open, and it is the **second** call that
            // carries the live CAEXDocument, not the first. The host's order (verified in the SDK
            // snapshot, ActiveDocumentViewModel.PropagateFileOpenEventToPlugins) is:
            //   PublishAutomationMLFileAndObject -> our override forwards to ChangeAMLFilePath  (#1)
            //   DocumentLoaded(document)         -> captured into _pendingLiveDocument
            //   ChangeAMLFilePath                                                               (#2)
            // so #1 arrives before DocumentLoaded has fired and loads a private re-parse with
            // IsEditorDocument = false; #2 then legitimately reloads to swap in the editor's live
            // instance, which is what makes selection-in-tree work. Both are real loads.
            // This guard is for a *third* kind of call — same path, no live document, and the
            // controller already holding the editor's live document for it — which would replace
            // that live instance with a private parse and permanently disable selection.
            if (liveDocument is null
                && string.Equals(amlFilePath, _loadedAmlPath, StringComparison.OrdinalIgnoreCase)
                && _controller.Model is not null
                && _controller.IsEditorDocument)
            {
                return;
            }

            if (_controller.State is PeaControllerState.Connected or PeaControllerState.Connecting)
                await _controller.DisconnectAsync(CancellationToken.None);

            var document = liveDocument ?? CAEXDocument.LoadFromFile(amlFilePath);
            _refusedOnThisLoad = null;
            _controller.LoadDocument(document, source, isEditorDocument: liveDocument is not null);
            var refused = _refusedOnThisLoad;
            _refusedOnThisLoad = null;
            // The controller cleared the endpoint override; the selected candidate is the view's
            // half of the same state and must not survive into a different document either. The
            // AvailableEndpoints rebuild also drops it from the collection, but relying on the
            // ComboBox nulling SelectedItem as a side effect is how it stayed stale before.
            SelectedEndpoint = null;
            // _noticeShownForPath is deliberately NOT reset here — see its field doc comment.
            _selectInTreeReasonMemo.Clear();
            _loadedAmlPath = amlFilePath;
            RaiseNonContainerNoticeIfNeeded();
            if (refused is not null) VersionRefused?.Invoke(this, new MtpVersionRefusedEventArgs(amlFilePath, refused));
        }
        catch (Exception ex)
        {
            ErrorText = ex.Message;
        }
    }

    private async Task OnDocumentClosedSafeAsync()
    {
        try
        {
            if (_controller.State is PeaControllerState.Connected or PeaControllerState.Connecting)
                await _controller.DisconnectAsync(CancellationToken.None);
            _controller.UnloadDocument();
            _selectInTreeReasonMemo.Clear();
            _loadedAmlPath = null;
            // _noticeShownForPath is deliberately NOT reset here — see its field doc comment. A
            // close arrives mid-swap when the editor opens one document over another, so clearing
            // it here re-armed the notice between the incoming document's two loads.
        }
        catch (Exception ex)
        {
            ErrorText = ex.Message;
        }
    }

    private async Task ConnectAsync()
    {
        var endpoint = _controller.EndpointCandidates.Count == 1
            ? _controller.EndpointCandidates[0]
            : SelectedEndpoint!;
        if (!string.IsNullOrWhiteSpace(EndpointUrlOverride))
            endpoint = endpoint with { Url = EndpointUrlOverride };

        var settings = _settingsStore.Load();
        await _controller.ConnectAsync(
            endpoint, settings, SessionName, ApplicationName, TimeSpan.FromSeconds(SessionTimeoutSeconds),
            CancellationToken.None);

        if (!settings.StartInMonitorMode) _controller.Arm();
    }

    private void Refresh()
    {
        ErrorText = (IsVersionRefusal ? null : _controller.ExtractionError) ?? _controller.ConnectionError;

        // Update-in-place, matching UpdateServiceRows's shape: clearing and rebuilding this
        // collection every tick (the prior approach) transiently empties it, which resets the
        // ComboBox's two-way-bound SelectedItem to null and takes SelectedEndpoint with it — on a
        // multi-endpoint MTP, every refresh after the first silently dropped the user's choice.
        var wanted = _controller.EndpointCandidates.Count > 1
            ? _controller.EndpointCandidates
            : (IReadOnlyList<EndpointCandidate>)[];

        for (var i = AvailableEndpoints.Count - 1; i >= 0; i--)
            if (!wanted.Contains(AvailableEndpoints[i])) AvailableEndpoints.RemoveAt(i);
        foreach (var candidate in wanted)
            if (!AvailableEndpoints.Contains(candidate)) AvailableEndpoints.Add(candidate);

        StatusText = _controller.State switch
        {
            PeaControllerState.Idle => "No document loaded.",
            PeaControllerState.Extracted when _controller.EndpointCandidates.Count == 0 =>
                "This MTP declares no OPC UA server.",
            PeaControllerState.Extracted => "Disconnected.",
            PeaControllerState.Connecting => "Connecting…",
            PeaControllerState.Connected => $"Connected  {CurrentEndpointUrl()}",
            PeaControllerState.Faulted => "Connection failed.",
            _ => string.Empty
        };

        UpdateServiceRows();
        UpdateExpandedDetail();

        ConnectionCommand.RaiseCanExecuteChanged();
        ArmCommand.RaiseCanExecuteChanged();
        DisarmCommand.RaiseCanExecuteChanged();
        ForceVersionCommand.RaiseCanExecuteChanged();

        OnPropertyChanged(nameof(IsArmed));
        OnPropertyChanged(nameof(IsMonitoring));
        OnPropertyChanged(nameof(IsFaulted));
        OnPropertyChanged(nameof(ConnectionState));
        OnPropertyChanged(nameof(ConnectionButtonText));
        OnPropertyChanged(nameof(ShowConnectionButton));
        OnPropertyChanged(nameof(ModuleName));
        OnPropertyChanged(nameof(EndpointUrlText));
        OnPropertyChanged(nameof(ServiceCountText));
        OnPropertyChanged(nameof(EmptyStateText));
        OnPropertyChanged(nameof(ShowOpenMtpLink));
        OnPropertyChanged(nameof(ShowCertificateManagerLink));
        OnPropertyChanged(nameof(VersionFlair));
        OnPropertyChanged(nameof(IsVersionAuto));
        OnPropertyChanged(nameof(IsVersionForced11));
        OnPropertyChanged(nameof(IsVersionForced20));
    }

    /// <summary>Called by <c>PluginView.ApplyTheme</c> after <see cref="Theming.StatusBrushes"/>
    /// has been re-applied. The box brushes are resolved at get-time, so without this the state
    /// machine keeps painting the previous theme's palette until the next snapshot arrives —
    /// which, on an idle PEA, may be never.</summary>
    public void OnThemeChanged() => ExpandedDetail?.Machine.RefreshBrushes();

    /// <summary>The URL actually driving the live connection — not re-derived from
    /// <see cref="PeaController.EndpointCandidates"/>/<see cref="SelectedEndpoint"/>, since those never reflect
    /// <see cref="EndpointUrlOverride"/> and would silently show the MTP's declared value instead of
    /// whatever endpoint Connect actually used.</summary>
    private string CurrentEndpointUrl() => _controller.ConnectedEndpointUrl ?? string.Empty;

    private void UpdateServiceRows()
    {
        // DisconnectAsync (and the automatic Connected -> Faulted transition on a lost keep-alive,
        // see PeaController.OnConnectionStateChanged) only clears the live accumulators — Model and
        // Model.Services survive untouched, so an expanded row's Snapshot silently becomes
        // ServiceSnapshot.Empty instead of vanishing from currentRefIds below. Neither of this
        // method's other two clearing branches fires on a plain disconnect, which is how a
        // Task 9 review caught an expanded row left open on an empty body after Disconnect.
        //
        // Edge-triggered on leaving Connected, not level-triggered on "state != Connected": rows
        // (and expansion) are perfectly normal while merely Extracted — Phase 4's checklist expects
        // rows before the first Connect — so a user who expands a row while already disconnected
        // must not have the very next refresh tick undo it.
        var leavingConnected = _previousConnectionState == PeaControllerState.Connected
            && _controller.State != PeaControllerState.Connected;
        _previousConnectionState = _controller.State;

        if (_controller.Model is null || _controller.Snapshot is not { } snapshot)
        {
            // Clearing Services without clearing the expansion is how the known-gaps.md orphan came
            // back: the row object survives in ExpandedService with IsExpanded still true, and the
            // next document to load renders its body against a service that no longer exists.
            Services.Clear();
            ExpandedService = null;
            return;
        }

        var currentRefIds = new HashSet<string>();
        foreach (var service in _controller.Model.Services)
        {
            currentRefIds.Add(service.RefId);
            var serviceSnapshot = snapshot.ByServiceRefId.TryGetValue(service.RefId, out var s)
                ? s
                : ServiceSnapshot.Empty;

            var existing = Services.FirstOrDefault(row => row.RefId == service.RefId);
            if (existing is not null)
                existing.UpdateSnapshot(service, serviceSnapshot);
            else
                Services.Add(new ServiceRowViewModel(
                    service, serviceSnapshot, SelectInTree, SelectInTreeUnavailableReason));
        }

        for (var i = Services.Count - 1; i >= 0; i--)
            if (!currentRefIds.Contains(Services[i].RefId)) Services.RemoveAt(i);

        // The expanded row must not outlive the service it describes (known-gaps.md).
        if (ExpandedService is { } expanded && !currentRefIds.Contains(expanded.RefId))
            ExpandedService = null;

        // The Connected -> not-Connected edge computed above. The setter is itself idempotent
        // (a no-op once ExpandedService is already null), so this cannot fight a row expanded
        // while disconnected on any later, non-edge tick.
        if (leavingConnected) ExpandedService = null;
    }

    private void UpdateExpandedDetail()
    {
        if (ExpandedService is null || _controller.Model is null)
        {
            ExpandedDetail = null;
            return;
        }

        var service = _controller.Model.Services.FirstOrDefault(s => s.RefId == ExpandedService.RefId);
        if (service is null)
        {
            ExpandedDetail = null;
            return;
        }

        // Falls back to Empty for the same reason UpdateServiceRows does: a service extracted but
        // not yet subscribed still has a row, and expanding it must show its (locked, blank) body
        // rather than nothing at all.
        var serviceSnapshot =
            _controller.Snapshot is { } snapshot &&
            snapshot.ByServiceRefId.TryGetValue(service.RefId, out var s)
                ? s
                : ServiceSnapshot.Empty;

        if (ExpandedDetail is { } current && current.RefId == service.RefId)
            current.UpdateSnapshot(serviceSnapshot);
        else
            ExpandedDetail = new ServiceDetailViewModel(
                service, serviceSnapshot, _controller, ConfirmDisruptiveCommand,
                ex => ErrorText = ex.Message, _resolveBrush);
    }

    private bool ConfirmDisruptiveCommand(ServiceCommand command, string currentStateText, string serviceDisplayName)
    {
        if (!_settingsStore.Load().ConfirmDisruptiveCommands) return true;

        var result = MessageBox.Show(
            $"{command} '{serviceDisplayName}' while it is {currentStateText}?",
            "Confirm command",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        return result == MessageBoxResult.Yes;
    }
}

/// <summary>A load refused for its MTP version: which document, and the decision.</summary>
/// <param name="AmlPath">The path the document was loaded from.</param>
/// <param name="Version">The version decision, carrying <see cref="MtpVersionInfo.RefusalReason"/>.</param>
public sealed record MtpVersionRefusedEventArgs(string AmlPath, MtpVersionInfo Version);
