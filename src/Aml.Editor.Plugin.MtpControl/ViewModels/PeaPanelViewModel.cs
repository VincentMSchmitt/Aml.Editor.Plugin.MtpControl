using System.Collections.ObjectModel;
using System.Windows;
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
    private string _statusText = "No document loaded.";
    private string? _errorText;
    private EndpointCandidate? _selectedEndpoint;
    private ServiceRowViewModel? _selectedService;
    private ServiceDetailViewModel? _selectedServiceDetail;
    private readonly IPluginSettingsStore<PluginSettings> _settingsStore;

    private string _sessionName = "Aml.Editor.Plugin.MtpControl";
    private string _applicationName = "Aml.Editor.Plugin.MtpControl";
    private int _sessionTimeoutSeconds = 60;
    private string? _endpointUrlOverride;
    private string? _lastSavedManifestPath;

    public PeaPanelViewModel(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;

        var settingsPath = SettingsPath.InRoamingAppData("Aml.Editor.Plugin.MtpControl");
        _settingsStore = new JsonSettingsStore<PluginSettings>(settingsPath);

        _controller = new PeaController(
            options => new PeaConnection(options, new WpfCertificateTrustDecider(dispatcher)),
            credentialStoreFactory: url => new WindowsCredentialManagerStore(CredentialTarget.For(url)));
        _controller.Changed += (_, _) => _dispatcher.Invoke(Refresh);

        ConnectCommand = new AsyncRelayCommand(ConnectAsync, () => CanConnect, ex => ErrorText = ex.Message);
        DisconnectCommand = new AsyncRelayCommand(
            () => _controller.DisconnectAsync(CancellationToken.None), () => CanDisconnect, ex => ErrorText = ex.Message);
        ArmCommand = new RelayCommand(_controller.Arm, () => _controller.State == PeaControllerState.Connected && !IsArmed);
        DisarmCommand = new RelayCommand(_controller.Disarm, () => IsArmed);

        Refresh();
    }

    public ObservableCollection<EndpointCandidate> AvailableEndpoints { get; } = [];

    public ObservableCollection<ServiceRowViewModel> Services { get; } = [];

    public EndpointCandidate? SelectedEndpoint
    {
        get => _selectedEndpoint;
        set { if (SetField(ref _selectedEndpoint, value)) ConnectCommand.RaiseCanExecuteChanged(); }
    }

    public ServiceRowViewModel? SelectedService
    {
        get => _selectedService;
        set { if (SetField(ref _selectedService, value)) UpdateSelectedDetail(); }
    }

    public ServiceDetailViewModel? SelectedServiceDetail
    {
        get => _selectedServiceDetail;
        private set => SetField(ref _selectedServiceDetail, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetField(ref _statusText, value);
    }

    public string? ErrorText
    {
        get => _errorText;
        private set => SetField(ref _errorText, value);
    }

    /// <summary>Session-scoped Connect parameters (design spec §1.1) — edited only via the Settings
    /// window's Connection tab; <see cref="ConnectAsync"/> uses these instead of hardcoded values.</summary>
    public string SessionName { get => _sessionName; set => SetField(ref _sessionName, value); }
    public string ApplicationName { get => _applicationName; set => SetField(ref _applicationName, value); }
    public int SessionTimeoutSeconds { get => _sessionTimeoutSeconds; set => SetField(ref _sessionTimeoutSeconds, value); }

    /// <summary>Session-scoped override of the MTP's declared endpoint URL, edited via the Settings
    /// window's Connection tab (design spec §6.3) — the write-back into the MTP file itself is
    /// deferred to phase 8.</summary>
    public string? EndpointUrlOverride { get => _endpointUrlOverride; set => SetField(ref _endpointUrlOverride, value); }

    public AsyncRelayCommand ConnectCommand { get; }

    public AsyncRelayCommand DisconnectCommand { get; }

    public bool IsArmed => _controller.Armed == ArmedState.Control;

    public PeaController Controller => _controller;

    /// <summary>The MTP's actual declared endpoint, with no session override applied — the correct
    /// baseline for "does this differ from what the document declares" comparisons (e.g. the
    /// Settings window's Apply-to-MTP gating). <see cref="CurrentEndpoint"/> is the session-effective
    /// value (declared + override); the two must not be conflated, or a caller-visible edit that
    /// matches an already-active override reads as "no change."</summary>
    public EndpointCandidate? DeclaredEndpoint =>
        _controller.EndpointCandidates.Count == 1 ? _controller.EndpointCandidates[0] : SelectedEndpoint;

    public EndpointCandidate? CurrentEndpoint
    {
        get
        {
            var endpoint = DeclaredEndpoint;
            if (endpoint is null) return null;
            return EndpointUrlOverride is not null ? endpoint with { Url = EndpointUrlOverride } : endpoint;
        }
    }

    public string? LastSavedManifestPath => _lastSavedManifestPath;

    public void OnDocumentSaved(string path) => _lastSavedManifestPath = path;

    public void ClearLastSavedManifestPath() => _lastSavedManifestPath = null;

    public RelayCommand ArmCommand { get; private set; } = null!;

    public RelayCommand DisarmCommand { get; private set; } = null!;

    private bool CanConnect =>
        _controller.State == PeaControllerState.Extracted
        && _controller.EndpointCandidates.Count > 0
        && (_controller.EndpointCandidates.Count == 1 || SelectedEndpoint is not null);

    private bool CanDisconnect => _controller.State is PeaControllerState.Connected or PeaControllerState.Faulted;

    /// <summary>Called from <see cref="PluginView.ChangeAMLFilePath"/>. Fire-and-forget by design
    /// — the editor's own call must not block (mirrors MtpVerification's ActivateSafeAsync).
    /// <paramref name="liveDocument"/> is the editor's own <see cref="CAEXDocument"/> instance when
    /// the host provided one via <c>DocumentLoaded</c> — using it instead of re-parsing from disk is
    /// what makes an "Apply to MTP" edit an ordinary editor edit with a dirty flag and undo (parent
    /// design spec §6.1 "one document, not two"). Falls back to <c>LoadFromFile</c> when null (a
    /// host that never calls <c>DocumentLoaded</c>).</summary>
    public void OnDocumentPathChanged(string amlFilePath, MtpSource source, CAEXDocument? liveDocument) =>
        _ = OnDocumentPathChangedSafeAsync(amlFilePath, source, liveDocument);

    /// <summary>Called from <see cref="PluginView.DocumentUnLoaded"/>.</summary>
    public void OnDocumentClosed() => _ = OnDocumentClosedSafeAsync();

    private async Task OnDocumentPathChangedSafeAsync(string amlFilePath, MtpSource source, CAEXDocument? liveDocument)
    {
        try
        {
            if (_controller.State is PeaControllerState.Connected or PeaControllerState.Connecting)
                await _controller.DisconnectAsync(CancellationToken.None);

            var document = liveDocument ?? CAEXDocument.LoadFromFile(amlFilePath);
            _controller.LoadDocument(document, source);
            _lastSavedManifestPath = null;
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
            _lastSavedManifestPath = null;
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
        ErrorText = _controller.ExtractionError ?? _controller.ConnectionError;

        AvailableEndpoints.Clear();
        if (_controller.EndpointCandidates.Count > 1)
            foreach (var candidate in _controller.EndpointCandidates)
                AvailableEndpoints.Add(candidate);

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
        UpdateSelectedDetail();

        ConnectCommand.RaiseCanExecuteChanged();
        DisconnectCommand.RaiseCanExecuteChanged();
        ArmCommand.RaiseCanExecuteChanged();
        DisarmCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsArmed));
    }

    /// <summary>The URL actually driving the live connection — not re-derived from
    /// <see cref="EndpointCandidates"/>/<see cref="SelectedEndpoint"/>, since those never reflect
    /// <see cref="EndpointUrlOverride"/> and would silently show the MTP's declared value instead of
    /// whatever endpoint Connect actually used.</summary>
    private string CurrentEndpointUrl() => _controller.ConnectedEndpointUrl ?? string.Empty;

    private void UpdateServiceRows()
    {
        if (_controller.Model is null || _controller.Snapshot is not { } snapshot)
        {
            Services.Clear();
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
                existing.UpdateSnapshot(serviceSnapshot);
            else
                Services.Add(new ServiceRowViewModel(service.RefId, service.DisplayName, serviceSnapshot));
        }

        for (var i = Services.Count - 1; i >= 0; i--)
            if (!currentRefIds.Contains(Services[i].RefId)) Services.RemoveAt(i);
    }

    private void UpdateSelectedDetail()
    {
        if (SelectedService is null || _controller.Model is null || _controller.Snapshot is not { } snapshot)
        {
            SelectedServiceDetail = null;
            return;
        }

        var service = _controller.Model.Services.FirstOrDefault(s => s.RefId == SelectedService.RefId);
        if (service is null || !snapshot.ByServiceRefId.TryGetValue(service.RefId, out var serviceSnapshot))
        {
            SelectedServiceDetail = null;
            return;
        }

        if (SelectedServiceDetail is { } current && current.RefId == service.RefId)
            current.UpdateSnapshot(serviceSnapshot);
        else
            SelectedServiceDetail = new ServiceDetailViewModel(
                service, serviceSnapshot, _controller, ConfirmDisruptiveCommand, ex => ErrorText = ex.Message);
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
