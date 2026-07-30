using System.Collections.ObjectModel;
using System.Windows.Threading;
using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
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

    public PeaPanelViewModel(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _controller = new PeaController(options => new PeaConnection(options, new RejectingTrustDecider()));
        _controller.Changed += (_, _) => _dispatcher.Invoke(Refresh);

        ConnectCommand = new AsyncRelayCommand(ConnectAsync, () => CanConnect, ex => ErrorText = ex.Message);
        DisconnectCommand = new AsyncRelayCommand(
            () => _controller.DisconnectAsync(CancellationToken.None), () => CanDisconnect, ex => ErrorText = ex.Message);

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

    public AsyncRelayCommand ConnectCommand { get; }

    public AsyncRelayCommand DisconnectCommand { get; }

    private bool CanConnect =>
        _controller.State == PeaControllerState.Extracted
        && _controller.EndpointCandidates.Count > 0
        && (_controller.EndpointCandidates.Count == 1 || SelectedEndpoint is not null);

    private bool CanDisconnect => _controller.State is PeaControllerState.Connected or PeaControllerState.Faulted;

    /// <summary>Called from <see cref="PluginView.ChangeAMLFilePath"/>. Fire-and-forget by design
    /// — the editor's own call must not block (mirrors MtpVerification's ActivateSafeAsync).</summary>
    public void OnDocumentPathChanged(string amlFilePath) => _ = OnDocumentPathChangedSafeAsync(amlFilePath);

    /// <summary>Called from <see cref="PluginView.DocumentUnLoaded"/>.</summary>
    public void OnDocumentClosed() => _ = OnDocumentClosedSafeAsync();

    private async Task OnDocumentPathChangedSafeAsync(string amlFilePath)
    {
        try
        {
            if (_controller.State is PeaControllerState.Connected or PeaControllerState.Connecting)
                await _controller.DisconnectAsync(CancellationToken.None);

            var document = CAEXDocument.LoadFromFile(amlFilePath);
            _controller.LoadDocument(document);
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
        }
        catch (Exception ex)
        {
            ErrorText = ex.Message;
        }
    }

    private Task ConnectAsync()
    {
        var endpoint = _controller.EndpointCandidates.Count == 1
            ? _controller.EndpointCandidates[0]
            : SelectedEndpoint!;
        return _controller.ConnectAsync(endpoint, CancellationToken.None);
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

        Services.Clear();
        if (_controller.Model is not null && _controller.Snapshot is { } snapshot)
        {
            foreach (var service in _controller.Model.Services)
            {
                var serviceSnapshot = snapshot.ByServiceRefId.TryGetValue(service.RefId, out var s)
                    ? s
                    : ServiceSnapshot.Empty;
                Services.Add(new ServiceRowViewModel(service.RefId, service.DisplayName, serviceSnapshot));
            }
        }

        UpdateSelectedDetail();

        ConnectCommand.RaiseCanExecuteChanged();
        DisconnectCommand.RaiseCanExecuteChanged();
    }

    private string CurrentEndpointUrl() =>
        (_controller.EndpointCandidates.Count == 1 ? _controller.EndpointCandidates[0] : SelectedEndpoint)?.Url
        ?? string.Empty;

    private void UpdateSelectedDetail()
    {
        if (SelectedService is null || _controller.Model is null || _controller.Snapshot is not { } snapshot)
        {
            SelectedServiceDetail = null;
            return;
        }

        var service = _controller.Model.Services.FirstOrDefault(s => s.RefId == SelectedService.RefId);
        SelectedServiceDetail = service is not null && snapshot.ByServiceRefId.TryGetValue(service.RefId, out var serviceSnapshot)
            ? new ServiceDetailViewModel(service, serviceSnapshot)
            : null;
    }
}
