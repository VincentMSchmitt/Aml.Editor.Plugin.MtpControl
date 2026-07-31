using System.Collections.ObjectModel;
using Opc.Ua;
using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Credentials;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.Settings;
using Aml.Editor.Plugin.MtpControl.Core.Trust;
using Aml.Editor.Plugin.MtpControl.Credentials;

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
    private readonly PluginSettings _loaded;
    private readonly EndpointCandidate _mtpEndpoint;
    private readonly string _loadedSessionName;
    private readonly string _loadedApplicationName;
    private readonly int _loadedSessionTimeoutSeconds;
    private readonly string? _loadedIdentityPassword;
    private readonly CertificateTrustStore _certificateTrustStore;

    private bool _startInMonitorMode;
    private bool _confirmDisruptiveCommands;
    private bool _openAmlInEditor;
    private bool _writeEndpointToMtp;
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

    public SettingsWindowViewModel(
        IPluginSettingsStore<PluginSettings> store, PeaController controller, EndpointCandidate mtpEndpoint,
        string currentSessionName, string currentApplicationName, int currentSessionTimeoutSeconds)
    {
        _store = store;
        _controller = controller;
        _mtpEndpoint = mtpEndpoint;
        _loaded = _store.Load();

        _startInMonitorMode = _loaded.StartInMonitorMode;
        _confirmDisruptiveCommands = _loaded.ConfirmDisruptiveCommands;
        _openAmlInEditor = _loaded.OpenAmlInEditor;
        _writeEndpointToMtp = _loaded.WriteEndpointToMtp;

        _endpointUrl = mtpEndpoint.Url;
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

        ResetEndpointCommand = new RelayCommand(() => EndpointUrl = _mtpEndpoint.Url);

        var trustStore = new CertificateTrustStore(PkiPaths.Default);
        CertificatesTab = new CertificateManagerViewModel(trustStore);
        _certificateTrustStore = trustStore;
        RegenerateOwnCertificateCommand = new AsyncRelayCommand(RegenerateOwnCertificateAsync, onError: ex => ErrorText = ex.Message);
        _ = LoadOwnCertificateAsync();

        SaveCommand = new AsyncRelayCommand(SaveAsync, onError: ex => ErrorText = ex.Message);
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
    }

    private static string CredentialTargetName(string endpointUrl) => CredentialTarget.For(endpointUrl);

    /// <summary>Raised by both Save (after a successful save) and Cancel; the window closes itself.</summary>
    public event EventHandler? CloseRequested;

    public bool StartInMonitorMode
    {
        get => _startInMonitorMode;
        set => SetField(ref _startInMonitorMode, value);
    }

    public bool ConfirmDisruptiveCommands
    {
        get => _confirmDisruptiveCommands;
        set => SetField(ref _confirmDisruptiveCommands, value);
    }

    public bool OpenAmlInEditor
    {
        get => _openAmlInEditor;
        set => SetField(ref _openAmlInEditor, value);
    }

    public bool WriteEndpointToMtp
    {
        get => _writeEndpointToMtp;
        set => SetField(ref _writeEndpointToMtp, value);
    }

    public string? ErrorText
    {
        get => _errorText;
        private set => SetField(ref _errorText, value);
    }

    // Connection tab

    public string EndpointUrl { get => _endpointUrl; set => SetField(ref _endpointUrl, value); }
    public string SessionName { get => _sessionName; set => SetField(ref _sessionName, value); }
    public string ApplicationName { get => _applicationName; set => SetField(ref _applicationName, value); }
    public int SessionTimeoutSeconds { get => _sessionTimeoutSeconds; set => SetField(ref _sessionTimeoutSeconds, value); }

    public RelayCommand ResetEndpointCommand { get; private set; } = null!;

    // Certificates tab

    public CertificateManagerViewModel CertificatesTab { get; private set; } = null!;

    public CertificateInfo? OwnCertificate { get => _ownCertificate; private set => SetField(ref _ownCertificate, value); }

    public string OwnCertificateText { get => _ownCertificateText; private set => SetField(ref _ownCertificateText, value); }

    public AsyncRelayCommand RegenerateOwnCertificateCommand { get; private set; } = null!;

    public string TrustedPeerPath => PkiPaths.Default.TrustedPeer;
    public string TrustedIssuerPath => PkiPaths.Default.TrustedIssuer;
    public string RejectedPath => PkiPaths.Default.Rejected;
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

    public MessageSecurityMode SecurityMode { get => _securityMode; set => SetField(ref _securityMode, value); }
    public string SecurityPolicyUri { get => _securityPolicyUri; set => SetField(ref _securityPolicyUri, value); }

    public IReadOnlyList<MessageSecurityMode> AvailableSecurityModes { get; } =
        [MessageSecurityMode.None, MessageSecurityMode.Sign, MessageSecurityMode.SignAndEncrypt];

    public ObservableCollection<string> DiscoveredPolicies { get; }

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

    public IdentityKind Identity { get => _identity; set => SetField(ref _identity, value); }
    public string? IdentityUserName { get => _identityUserName; set => SetField(ref _identityUserName, value); }
    public string? IdentityPassword { get => _identityPassword; set => SetField(ref _identityPassword, value); }
    public string? IdentityCertificateThumbprint
    {
        get => _identityCertificateThumbprint;
        set => SetField(ref _identityCertificateThumbprint, value);
    }
    public string? IdentityCertificatePfxPath
    {
        get => _identityCertificatePfxPath;
        set => SetField(ref _identityCertificatePfxPath, value);
    }

    public IReadOnlyList<IdentityKind> AvailableIdentityKinds { get; } =
        [IdentityKind.Anonymous, IdentityKind.UserName, IdentityKind.Certificate];

    // Subscriptions tab

    public int PublishingIntervalMs { get => _publishingIntervalMs; set => SetField(ref _publishingIntervalMs, value); }
    public int SamplingIntervalMs { get => _samplingIntervalMs; set => SetField(ref _samplingIntervalMs, value); }
    public uint QueueSize { get => _queueSize; set => SetField(ref _queueSize, value); }
    public bool DiscardOldest { get => _discardOldest; set => SetField(ref _discardOldest, value); }
    public uint KeepAliveCount { get => _keepAliveCount; set => SetField(ref _keepAliveCount, value); }
    public uint LifetimeCount { get => _lifetimeCount; set => SetField(ref _lifetimeCount, value); }
    public int ReconnectPeriodSeconds { get => _reconnectPeriodSeconds; set => SetField(ref _reconnectPeriodSeconds, value); }

    // Retry & reconnect tab

    public int RetryAttempts { get => _retryAttempts; set => SetField(ref _retryAttempts, value); }
    public int RetryInitialDelaySeconds { get => _retryInitialDelaySeconds; set => SetField(ref _retryInitialDelaySeconds, value); }
    public int RetryMaxDelaySeconds { get => _retryMaxDelaySeconds; set => SetField(ref _retryMaxDelaySeconds, value); }
    public int RetryAttemptTimeoutSeconds { get => _retryAttemptTimeoutSeconds; set => SetField(ref _retryAttemptTimeoutSeconds, value); }

    public AsyncRelayCommand SaveCommand { get; }

    public RelayCommand CancelCommand { get; }

    /// <summary>Set once a save has actually completed; <see cref="PluginView"/> reads this via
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
            EndpointUrl != _mtpEndpoint.Url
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
            OpenAmlInEditor = OpenAmlInEditor,
            WriteEndpointToMtp = WriteEndpointToMtp,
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
