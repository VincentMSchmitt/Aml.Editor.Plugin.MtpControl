using System.Collections.ObjectModel;
using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Credentials;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Trust;
using Aml.Editor.Plugin.MtpControl.Credentials;
using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>
/// Working-copy editor over <see cref="PluginSettings"/> (design spec §2.2) — loads a copy on
/// construction, only touches disk on <see cref="SaveCommand"/>; <see cref="CancelCommand"/>
/// discards it. Behaviour-tab fields apply immediately on Save since none of them affect a live
/// session; every other tab (Tasks 5-7) is requires-reconnect and prompts when connected.
/// </summary>
public sealed class SettingsWindowViewModel : ViewModelBase
{
    private readonly IPluginSettingsStore<PluginSettings> _store;
    private readonly PeaController _controller;
    private readonly Func<bool> _saveDocument;
    private readonly PluginSettings _loaded;
    private EndpointCandidate _mtpEndpoint;
    private readonly string _loadedEndpointUrl;
    private readonly string _loadedSessionName;
    private readonly string _loadedApplicationName;
    private readonly int _loadedSessionTimeoutSeconds;
    private readonly string? _loadedIdentityPassword;
    private readonly CertificateTrustStore _certificateTrustStore;

    private bool _startInMonitorMode;
    private bool _confirmDisruptiveCommands;
    private bool _selectInTreeOnDoubleClick;
    private bool _autoRepackOnSave;
    private bool _warnWhenMtpNotOpenedAsContainer;
    private string? _errorText;

    private string _endpointUrl;
    private string _sessionName;
    private string _applicationName;
    private int _sessionTimeoutSeconds;

    private MessageSecurityMode _securityMode;
    private string _securityPolicyUri = string.Empty;

    private IdentityKind _identity;
    private string? _identityUserName;
    private string? _identityPassword; // held only for this window's lifetime; never in PluginSettings
    private string? _identityCertificateThumbprint;
    private string? _identityCertificatePfxPath;

    private int _publishingIntervalMs;
    private int _samplingIntervalMs;
    private uint _queueSize;
    private bool _discardOldest;
    private uint _keepAliveCount;
    private uint _lifetimeCount;
    private int _reconnectPeriodSeconds;

    private int _retryAttempts;
    private int _retryInitialDelaySeconds;
    private int _retryMaxDelaySeconds;
    private int _retryAttemptTimeoutSeconds;

    private CertificateInfo? _ownCertificate;
    private string _ownCertificateText = "Loading…";

    /// <summary>Loads the current settings and builds every tab's state.</summary>
    /// <param name="store">Where settings are loaded from and saved to.</param>
    /// <param name="controller">The controller, used to write an edited endpoint back to the MTP.</param>
    /// <param name="mtpEndpoint">The endpoint declared by the loaded MTP, and the Reset target.</param>
    /// <param name="initialEndpointUrl">The URL currently in effect, which may be an override.</param>
    /// <param name="currentSessionName">The session name currently in effect.</param>
    /// <param name="currentApplicationName">The application name currently in effect.</param>
    /// <param name="currentSessionTimeoutSeconds">The session timeout currently in effect.</param>
    /// <param name="saveDocument">Saves the editor's document; returns false if the user declined.</param>
    public SettingsWindowViewModel(
        IPluginSettingsStore<PluginSettings> store, PeaController controller, EndpointCandidate mtpEndpoint,
        string initialEndpointUrl, string currentSessionName, string currentApplicationName,
        int currentSessionTimeoutSeconds, Func<bool> saveDocument)
    {
        _store = store;
        _controller = controller;
        _saveDocument = saveDocument;
        // The MTP's actual declared endpoint (PeaPanelViewModel.DeclaredEndpoint) — the comparison
        // baseline for CanApplyToMtp/ResetEndpointCommand. Deliberately NOT the session-effective
        // value: if it were, an already-active session override would make the two look identical
        // from the moment this window opens, permanently disabling Apply to MTP for that value even
        // though the document itself was never written to.
        _mtpEndpoint = mtpEndpoint;
        _loaded = _store.Load();

        _startInMonitorMode = _loaded.StartInMonitorMode;
        _confirmDisruptiveCommands = _loaded.ConfirmDisruptiveCommands;
        _selectInTreeOnDoubleClick = _loaded.SelectInTreeOnDoubleClick;
        _autoRepackOnSave = _loaded.AutoRepackOnSave;
        _warnWhenMtpNotOpenedAsContainer = _loaded.WarnWhenMtpNotOpenedAsContainer;

        // Shown to the user (may already reflect an active session override); kept separate from
        // _mtpEndpoint.Url above and snapshotted here so the reconnect-required check in SaveAsync
        // asks "did the user change anything in this window" rather than "does this differ from the
        // document" — those are different questions.
        _endpointUrl = initialEndpointUrl;
        _loadedEndpointUrl = initialEndpointUrl;
        _loadedSessionName = currentSessionName;
        _loadedApplicationName = currentApplicationName;
        _sessionName = currentSessionName;
        _applicationName = currentApplicationName;
        _sessionTimeoutSeconds = currentSessionTimeoutSeconds;
        _loadedSessionTimeoutSeconds = currentSessionTimeoutSeconds;
        _securityMode = _loaded.SecurityMode;
        _securityPolicyUri = _loaded.SecurityPolicyUri;

        _identity = _loaded.Identity;
        _identityUserName = _loaded.IdentityUserName;
        _identityCertificateThumbprint = _loaded.IdentityCertificateThumbprint;
        _identityCertificatePfxPath = _loaded.IdentityCertificatePfxPath;
        if (_identity == IdentityKind.UserName && !string.IsNullOrEmpty(_identityUserName))
            _identityPassword = _loadedIdentityPassword =
                new WindowsCredentialManagerStore(CredentialTargetName(mtpEndpoint.Url)).Get()?.Password;

        _publishingIntervalMs = (int)_loaded.PublishingInterval.TotalMilliseconds;
        _samplingIntervalMs = (int)_loaded.SamplingInterval.TotalMilliseconds;
        _queueSize = _loaded.QueueSize;
        _discardOldest = _loaded.DiscardOldest;
        _keepAliveCount = _loaded.KeepAliveCount;
        _lifetimeCount = _loaded.LifetimeCount;
        _reconnectPeriodSeconds = (int)_loaded.ReconnectPeriod.TotalSeconds;

        _retryAttempts = _loaded.RetryAttempts;
        _retryInitialDelaySeconds = (int)_loaded.RetryInitialDelay.TotalSeconds;
        _retryMaxDelaySeconds = (int)_loaded.RetryMaxDelay.TotalSeconds;
        _retryAttemptTimeoutSeconds = (int)_loaded.RetryAttemptTimeout.TotalSeconds;

        DiscoveredPolicies = [];
        DiscoverCommand = new AsyncRelayCommand(DiscoverAsync, onError: ex => ErrorText = ex.Message);

        ResetEndpointCommand = new RelayCommand(() => EndpointUrl = _mtpEndpoint.Url, CanResetEndpoint);

        var trustStore = new CertificateTrustStore(PkiPaths.Default);
        CertificatesTab = new CertificateManagerViewModel(trustStore);
        _certificateTrustStore = trustStore;
        RegenerateOwnCertificateCommand = new AsyncRelayCommand(RegenerateOwnCertificateAsync, onError: ex => ErrorText = ex.Message);
        _ = LoadOwnCertificateAsync();

        SaveCommand = new AsyncRelayCommand(SaveAsync, onError: ex => ErrorText = ex.Message);
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));

        ApplyToMtpCommand = new AsyncRelayCommand(ApplyToMtpAsync, CanApplyToMtp, ex => ErrorText = ex.Message);
    }

    private static string CredentialTargetName(string endpointUrl) => CredentialTarget.For(endpointUrl);

    /// <summary>Raised by both Save (after a successful save) and Cancel; the window closes itself.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Start the panel in Monitor rather than Control mode.</summary>
    public bool StartInMonitorMode
    {
        get => _startInMonitorMode;
        set => SetField(ref _startInMonitorMode, value);
    }

    /// <summary>Ask before Stop, Abort or Hold.</summary>
    public bool ConfirmDisruptiveCommands
    {
        get => _confirmDisruptiveCommands;
        set => SetField(ref _confirmDisruptiveCommands, value);
    }

    /// <summary>Double-clicking a service row shows it in the editor's AML tree.</summary>
    public bool SelectInTreeOnDoubleClick
    {
        get => _selectInTreeOnDoubleClick;
        set => SetField(ref _selectInTreeOnDoubleClick, value);
    }

    /// <summary>Repack the source container on every save of its extracted AML, unprompted.</summary>
    public bool AutoRepackOnSave
    {
        get => _autoRepackOnSave;
        set => SetField(ref _autoRepackOnSave, value);
    }

    /// <summary>Warn when an MTP is loaded that this plugin cannot repack.</summary>
    public bool WarnWhenMtpNotOpenedAsContainer
    {
        get => _warnWhenMtpNotOpenedAsContainer;
        set => SetField(ref _warnWhenMtpNotOpenedAsContainer, value);
    }

    /// <summary>The error currently on show, or null when there is none.</summary>
    public string? ErrorText
    {
        get => _errorText;
        private set => SetField(ref _errorText, value);
    }

    // Connection tab

    /// <summary>The endpoint URL to connect to. May differ from what the MTP declares.</summary>
    public string EndpointUrl
    {
        get => _endpointUrl;
        set
        {
            if (!SetField(ref _endpointUrl, value)) return;
            ApplyToMtpCommand.RaiseCanExecuteChanged();
            ResetEndpointCommand.RaiseCanExecuteChanged();
        }
    }
    /// <summary>The session name presented to the server.</summary>
    public string SessionName { get => _sessionName; set => SetField(ref _sessionName, value); }
    /// <summary>The application name presented to the server.</summary>
    public string ApplicationName { get => _applicationName; set => SetField(ref _applicationName, value); }
    /// <summary>How long the server should keep the session alive without contact.</summary>
    public int SessionTimeoutSeconds { get => _sessionTimeoutSeconds; set => SetField(ref _sessionTimeoutSeconds, value); }

    /// <summary>Restores <see cref="EndpointUrl"/> to what the MTP itself declares.</summary>
    public RelayCommand ResetEndpointCommand { get; private set; } = null!;

    /// <summary>Writes the edited endpoint back into the MTP document.</summary>
    public AsyncRelayCommand ApplyToMtpCommand { get; }

    private bool CanApplyToMtp() =>
        !string.IsNullOrWhiteSpace(EndpointUrl) && EndpointUrl != _mtpEndpoint.Url;

    /// <summary>Resetting is only meaningful while the edited URL still differs from the one
    /// declared in the open document — same baseline <see cref="CanApplyToMtp"/> compares against.</summary>
    private bool CanResetEndpoint() => EndpointUrl != _mtpEndpoint.Url;

    /// <summary>
    /// Writes the edited URL into the live document and then asks the editor to save it, so that
    /// "Write to MTP" means the value reached the file. For a container-backed document the save
    /// raises DocumentSaved, which is where the repack offer comes from — this method deliberately
    /// knows nothing about repacking.
    /// </summary>
    private async Task ApplyToMtpAsync()
    {
        ErrorText = null;
        await _controller.WriteEndpointToDocumentAsync(_mtpEndpoint.ElementId, EndpointUrl, CancellationToken.None);

        var refreshed = _controller.EndpointCandidates.FirstOrDefault(c => c.ElementId == _mtpEndpoint.ElementId);
        if (refreshed is not null) _mtpEndpoint = refreshed;

        ApplyToMtpCommand.RaiseCanExecuteChanged();
        ResetEndpointCommand.RaiseCanExecuteChanged();

        // A false return means the host never wired IEditorCommanding — a degradation, not a
        // failure. Every other unsuccessful outcome throws and reaches ErrorText via the command's
        // onError hook. Neither is reported as success.
        if (!_saveDocument())
            ErrorText = "The endpoint was written to the document. Save in the editor to apply it.";
    }

    // Certificates tab

    /// <summary>The Certificates tab's own view model.</summary>
    public CertificateManagerViewModel CertificatesTab { get; private set; } = null!;

    /// <summary>This client's own application instance certificate, if one exists yet.</summary>
    public CertificateInfo? OwnCertificate { get => _ownCertificate; private set => SetField(ref _ownCertificate, value); }

    /// <summary>The own certificate summarised for display, or a placeholder when there is none.</summary>
    public string OwnCertificateText { get => _ownCertificateText; private set => SetField(ref _ownCertificateText, value); }

    /// <summary>Replaces the own certificate. Every server that trusted the old one will prompt again.</summary>
    public AsyncRelayCommand RegenerateOwnCertificateCommand { get; private set; } = null!;

    /// <summary>Folder holding trusted peer certificates.</summary>
    public string TrustedPeerPath => PkiPaths.Default.TrustedPeer;
    /// <summary>Folder holding trusted issuer (CA) certificates.</summary>
    public string TrustedIssuerPath => PkiPaths.Default.TrustedIssuer;
    /// <summary>Folder holding rejected certificates.</summary>
    public string RejectedPath => PkiPaths.Default.Rejected;
    /// <summary>Folder holding this client's own certificate.</summary>
    public string OwnPath => PkiPaths.Default.Own;

    private async Task LoadOwnCertificateAsync()
    {
        OwnCertificate = await _certificateTrustStore.GetOwnCertificateAsync(CancellationToken.None);
        OwnCertificateText = OwnCertificate is { } cert
            ? $"{cert.Subject}\nThumbprint: {cert.Thumbprint}\nValid: {cert.NotBefore:yyyy-MM-dd} to {cert.NotAfter:yyyy-MM-dd}"
            : "No certificate yet — one is created on the next connection attempt.";
    }

    private async Task RegenerateOwnCertificateAsync()
    {
        var result = System.Windows.MessageBox.Show(
            "Delete the current application certificate? A new one will be generated on your next connection attempt.",
            "Regenerate certificate",
            System.Windows.MessageBoxButton.YesNo,
            System.Windows.MessageBoxImage.Warning);
        if (result != System.Windows.MessageBoxResult.Yes) return;

        await _certificateTrustStore.RegenerateOwnCertificateAsync(CancellationToken.None);
        await LoadOwnCertificateAsync();
    }

    // Security tab

    /// <summary>Whether messages are signed, signed and encrypted, or neither.</summary>
    public MessageSecurityMode SecurityMode { get => _securityMode; set => SetField(ref _securityMode, value); }
    /// <summary>The security policy URI to negotiate. Must agree with <see cref="SecurityMode"/>.</summary>
    public string SecurityPolicyUri { get => _securityPolicyUri; set => SetField(ref _securityPolicyUri, value); }

    /// <summary>The security modes offered in the Security tab.</summary>
    public IReadOnlyList<MessageSecurityMode> AvailableSecurityModes { get; } =
        [MessageSecurityMode.None, MessageSecurityMode.Sign, MessageSecurityMode.SignAndEncrypt];

    /// <summary>Policies the server actually advertises, filled in by <see cref="DiscoverCommand"/>.</summary>
    public ObservableCollection<string> DiscoveredPolicies { get; }

    /// <summary>Queries the endpoint for the security policies it advertises.</summary>
    public AsyncRelayCommand DiscoverCommand { get; }

    private async Task DiscoverAsync()
    {
        ErrorText = null;
        var discovered = await PeaConnection.DiscoverSecurityPoliciesAsync(EndpointUrl, CancellationToken.None);
        DiscoveredPolicies.Clear();
        foreach (var (_, policyUri) in discovered)
            if (!DiscoveredPolicies.Contains(policyUri))
                DiscoveredPolicies.Add(policyUri);
    }

    // Identity tab

    /// <summary>Which kind of identity to present when connecting.</summary>
    public IdentityKind Identity { get => _identity; set => SetField(ref _identity, value); }
    /// <summary>The user name for a username identity.</summary>
    public string? IdentityUserName { get => _identityUserName; set => SetField(ref _identityUserName, value); }
    /// <summary>The password, held only in memory here and saved to the Windows Credential Manager.</summary>
    public string? IdentityPassword { get => _identityPassword; set => SetField(ref _identityPassword, value); }
    /// <summary>Thumbprint of the Windows-store certificate to authenticate with.</summary>
    public string? IdentityCertificateThumbprint
    {
        get => _identityCertificateThumbprint;
        set => SetField(ref _identityCertificateThumbprint, value);
    }
    /// <summary>Path to a <c>.pfx</c> to authenticate with. Not yet usable end to end — no password prompt exists.</summary>
    public string? IdentityCertificatePfxPath
    {
        get => _identityCertificatePfxPath;
        set => SetField(ref _identityCertificatePfxPath, value);
    }

    /// <summary>The identity kinds offered in the Identity tab.</summary>
    public IReadOnlyList<IdentityKind> AvailableIdentityKinds { get; } =
        [IdentityKind.Anonymous, IdentityKind.UserName, IdentityKind.Certificate];

    // Subscriptions tab

    /// <summary>How often the server sends a batch of changes, in milliseconds.</summary>
    public int PublishingIntervalMs { get => _publishingIntervalMs; set => SetField(ref _publishingIntervalMs, value); }
    /// <summary>How often the server samples each monitored item, in milliseconds.</summary>
    public int SamplingIntervalMs { get => _samplingIntervalMs; set => SetField(ref _samplingIntervalMs, value); }
    /// <summary>How many samples the server queues per item between publishes.</summary>
    public uint QueueSize { get => _queueSize; set => SetField(ref _queueSize, value); }
    /// <summary>On a full queue, drop the oldest sample rather than the newest.</summary>
    public bool DiscardOldest { get => _discardOldest; set => SetField(ref _discardOldest, value); }
    /// <summary>Publish intervals with no data before the server sends a keep-alive.</summary>
    public uint KeepAliveCount { get => _keepAliveCount; set => SetField(ref _keepAliveCount, value); }
    /// <summary>Publish intervals with no contact before the server drops the subscription.</summary>
    public uint LifetimeCount { get => _lifetimeCount; set => SetField(ref _lifetimeCount, value); }
    /// <summary>How long the reconnect handler waits between recovery attempts, in seconds.</summary>
    public int ReconnectPeriodSeconds { get => _reconnectPeriodSeconds; set => SetField(ref _reconnectPeriodSeconds, value); }

    // Retry & reconnect tab

    /// <summary>How many connect attempts to make in total, including the first.</summary>
    public int RetryAttempts { get => _retryAttempts; set => SetField(ref _retryAttempts, value); }
    /// <summary>The wait before the second connect attempt; doubles thereafter.</summary>
    public int RetryInitialDelaySeconds { get => _retryInitialDelaySeconds; set => SetField(ref _retryInitialDelaySeconds, value); }
    /// <summary>The ceiling the retry doubling is capped at, in seconds.</summary>
    public int RetryMaxDelaySeconds { get => _retryMaxDelaySeconds; set => SetField(ref _retryMaxDelaySeconds, value); }
    /// <summary>How long any single connect attempt may take, in seconds.</summary>
    public int RetryAttemptTimeoutSeconds { get => _retryAttemptTimeoutSeconds; set => SetField(ref _retryAttemptTimeoutSeconds, value); }

    /// <summary>Validates every tab, persists the settings, and closes the window.</summary>
    public AsyncRelayCommand SaveCommand { get; }

    /// <summary>Closes the window without saving.</summary>
    public RelayCommand CancelCommand { get; }

    /// <summary>Set once a save has actually completed; <see cref="Views.PluginView"/> reads this via
    /// <c>window.Closed</c> to decide whether to write the (possibly edited) session-scoped values
    /// back to <see cref="PeaPanelViewModel"/>.</summary>
    public bool Saved { get; private set; }

    private async Task SaveAsync()
    {
        ErrorText = null;

        if (SecurityMode == MessageSecurityMode.None
            ? !string.IsNullOrEmpty(SecurityPolicyUri) && SecurityPolicyUri != SecurityPolicies.None
            : string.IsNullOrEmpty(SecurityPolicyUri) || SecurityPolicyUri == SecurityPolicies.None)
        {
            ErrorText = SecurityMode == MessageSecurityMode.None
                ? "Security mode None cannot be combined with a real security policy."
                : $"Security mode {SecurityMode} requires a real security policy.";
            return;
        }

        var requiresReconnectChanged =
            EndpointUrl != _loadedEndpointUrl
            || SessionName != _loadedSessionName
            || ApplicationName != _loadedApplicationName
            || SessionTimeoutSeconds != _loadedSessionTimeoutSeconds
            || SecurityMode != _loaded.SecurityMode
            || SecurityPolicyUri != _loaded.SecurityPolicyUri
            || Identity != _loaded.Identity
            || IdentityUserName != _loaded.IdentityUserName
            || IdentityPassword != _loadedIdentityPassword
            || IdentityCertificateThumbprint != _loaded.IdentityCertificateThumbprint
            || IdentityCertificatePfxPath != _loaded.IdentityCertificatePfxPath
            || PublishingIntervalMs != (int)_loaded.PublishingInterval.TotalMilliseconds
            || SamplingIntervalMs != (int)_loaded.SamplingInterval.TotalMilliseconds
            || QueueSize != _loaded.QueueSize
            || DiscardOldest != _loaded.DiscardOldest
            || KeepAliveCount != _loaded.KeepAliveCount
            || LifetimeCount != _loaded.LifetimeCount
            || ReconnectPeriodSeconds != (int)_loaded.ReconnectPeriod.TotalSeconds
            || RetryAttempts != _loaded.RetryAttempts
            || RetryInitialDelaySeconds != (int)_loaded.RetryInitialDelay.TotalSeconds
            || RetryMaxDelaySeconds != (int)_loaded.RetryMaxDelay.TotalSeconds
            || RetryAttemptTimeoutSeconds != (int)_loaded.RetryAttemptTimeout.TotalSeconds;

        if (Identity == IdentityKind.UserName && !string.IsNullOrEmpty(IdentityUserName)
            && !string.IsNullOrEmpty(IdentityPassword))
        {
            new WindowsCredentialManagerStore(CredentialTargetName(EndpointUrl))
                .Set(new StoredCredential(IdentityUserName, IdentityPassword));
        }

        var toSave = new PluginSettings
        {
            StartInMonitorMode = StartInMonitorMode,
            ConfirmDisruptiveCommands = ConfirmDisruptiveCommands,
            SelectInTreeOnDoubleClick = SelectInTreeOnDoubleClick,
            AutoRepackOnSave = AutoRepackOnSave,
            WarnWhenMtpNotOpenedAsContainer = WarnWhenMtpNotOpenedAsContainer,
            SecurityMode = SecurityMode,
            SecurityPolicyUri = SecurityPolicyUri,
            Identity = Identity,
            IdentityUserName = IdentityUserName,
            IdentityCertificateThumbprint = IdentityCertificateThumbprint,
            IdentityCertificatePfxPath = IdentityCertificatePfxPath,
            PublishingInterval = TimeSpan.FromMilliseconds(PublishingIntervalMs),
            SamplingInterval = TimeSpan.FromMilliseconds(SamplingIntervalMs),
            QueueSize = QueueSize,
            DiscardOldest = DiscardOldest,
            KeepAliveCount = KeepAliveCount,
            LifetimeCount = LifetimeCount,
            ReconnectPeriod = TimeSpan.FromSeconds(ReconnectPeriodSeconds),
            RetryAttempts = RetryAttempts,
            RetryInitialDelay = TimeSpan.FromSeconds(RetryInitialDelaySeconds),
            RetryMaxDelay = TimeSpan.FromSeconds(RetryMaxDelaySeconds),
            RetryAttemptTimeout = TimeSpan.FromSeconds(RetryAttemptTimeoutSeconds)
        };

        if (requiresReconnectChanged && _controller.State == PeaControllerState.Connected)
        {
            var result = System.Windows.MessageBox.Show(
                "Reconnect now with the new settings, or apply them on the next connection attempt?",
                "Settings changed",
                System.Windows.MessageBoxButton.YesNo,
                System.Windows.MessageBoxImage.Question);

            _store.Save(toSave);
            Saved = true;

            if (result == System.Windows.MessageBoxResult.Yes)
            {
                // A failure here (from either call) propagates out of SaveAsync and is caught by
                // SaveCommand's onError, which sets ErrorText — this happens before CloseRequested
                // is raised below, so the window stays open and shows the failure instead of
                // closing on top of a broken reconnect.
                await _controller.DisconnectAsync(CancellationToken.None);
                var endpoint = _mtpEndpoint with { Url = EndpointUrl };
                await _controller.ConnectAsync(
                    endpoint, toSave, SessionName, ApplicationName, TimeSpan.FromSeconds(SessionTimeoutSeconds),
                    CancellationToken.None);
            }
        }
        else
        {
            _store.Save(toSave);
            Saved = true;
        }

        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
