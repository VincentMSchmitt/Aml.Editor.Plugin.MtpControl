using System.Collections.ObjectModel;
using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>The expanded detail for the selected service: procedure, operation mode, source mode
/// and their channel indicators (parent spec §7.1's mock). Mutable and updated in place by
/// <see cref="UpdateSnapshot"/> — <see cref="RefId"/> is how <see cref="PeaPanelViewModel"/>
/// decides whether to update this instance or replace it with a new one.</summary>
public sealed class ServiceDetailViewModel : ViewModelBase
{
    private readonly PeaController _controller;
    private readonly Func<ServiceCommand, string, string, bool> _confirmDisruptive;
    private readonly Action<Exception> _onError;

    private static readonly HashSet<ServiceCommand> ConfirmBeforeCommands =
        [ServiceCommand.Stop, ServiceCommand.Abort, ServiceCommand.Hold];

    private string _stateText;
    private string _procedureText;
    private string _operationModeText;
    private string _sourceModeText;
    private string _operationChannelText;
    private string _sourceChannelText;

    public ServiceDetailViewModel(ServiceModel service, ServiceSnapshot snapshot, PeaController controller,
        Func<ServiceCommand, string, string, bool> confirmDisruptive, Action<Exception> onError)
    {
        RefId = service.RefId;
        DisplayName = service.DisplayName;
        Service = service;
        _controller = controller;
        _confirmDisruptive = confirmDisruptive;
        _onError = onError;

        _stateText = DescribeState(snapshot);
        _procedureText = DescribeProcedure(service, snapshot);
        _operationModeText = DescribeMode(snapshot.OperationMode, ("Off", "Off"), ("Operator", "Oper"), ("Automatic", "Auto"));
        _sourceModeText = DescribeMode(snapshot.SourceMode, ("Int", "Int"), ("Ext", "Ext"));
        _operationChannelText = $"channel: {snapshot.OperationMode.Channel?.DisplayName ?? "—"}";
        _sourceChannelText = $"src: {snapshot.SourceMode.Channel?.DisplayName ?? "—"}";

        BuildCommands();
        BuildProcedures();
        BuildModeOptions();
        UpdateCommandSurface(snapshot);
    }

    public string RefId { get; }

    public string DisplayName { get; }

    internal ServiceModel Service { get; }

    public string StateText
    {
        get => _stateText;
        private set => SetField(ref _stateText, value);
    }

    public string ProcedureText
    {
        get => _procedureText;
        private set => SetField(ref _procedureText, value);
    }

    public string OperationModeText
    {
        get => _operationModeText;
        private set => SetField(ref _operationModeText, value);
    }

    public string SourceModeText
    {
        get => _sourceModeText;
        private set => SetField(ref _sourceModeText, value);
    }

    public string OperationChannelText
    {
        get => _operationChannelText;
        private set => SetField(ref _operationChannelText, value);
    }

    public string SourceChannelText
    {
        get => _sourceChannelText;
        private set => SetField(ref _sourceChannelText, value);
    }

    public ObservableCollection<ServiceCommandButtonViewModel> Commands { get; } = [];

    public ObservableCollection<ProcedureOptionViewModel> Procedures { get; } = [];

    public ObservableCollection<ModeOptionViewModel> OperationModeOptions { get; } = [];

    public ObservableCollection<ModeOptionViewModel> SourceModeOptions { get; } = [];

    public void UpdateSnapshot(ServiceSnapshot snapshot)
    {
        StateText = DescribeState(snapshot);
        ProcedureText = DescribeProcedure(Service, snapshot);
        OperationModeText = DescribeMode(snapshot.OperationMode, ("Off", "Off"), ("Operator", "Oper"), ("Automatic", "Auto"));
        SourceModeText = DescribeMode(snapshot.SourceMode, ("Int", "Int"), ("Ext", "Ext"));
        OperationChannelText = $"channel: {snapshot.OperationMode.Channel?.DisplayName ?? "—"}";
        SourceChannelText = $"src: {snapshot.SourceMode.Channel?.DisplayName ?? "—"}";
        UpdateCommandSurface(snapshot);
    }

    private void BuildCommands()
    {
        foreach (var cmd in ServiceCommands.OperatorWritable)
        {
            var command = cmd;
            var button = new ServiceCommandButtonViewModel(command.ToString(), command, new AsyncRelayCommand(
                () => ExecuteCommandAsync(command),
                () => _controller.CanIssueCommand(RefId, command),
                _onError));
            Commands.Add(button);
        }
    }

    private async Task ExecuteCommandAsync(ServiceCommand command)
    {
        if (ConfirmBeforeCommands.Contains(command) && !_confirmDisruptive(command, StateText, DisplayName))
            return;

        await _controller.WriteCommandAsync(RefId, command, CancellationToken.None);
    }

    private void BuildProcedures()
    {
        foreach (var procedure in Service.Procedures)
        {
            if (procedure.ProcedureId is not { } id) continue;
            var procedureId = id;
            Procedures.Add(new ProcedureOptionViewModel(procedure.Name, procedureId, new AsyncRelayCommand(
                () => _controller.WriteProcedureAsync(RefId, procedureId, CancellationToken.None),
                () => _controller.CanWriteProcedure(RefId),
                _onError)));
        }
    }

    private void BuildModeOptions()
    {
        OperationModeOptions.Add(new ModeOptionViewModel("Off", new AsyncRelayCommand(
            () => _controller.WriteOperationModeAsync(RefId, OperationModeTarget.Off, CancellationToken.None),
            () => _controller.CanWriteMode(RefId), _onError)));
        OperationModeOptions.Add(new ModeOptionViewModel("Oper", new AsyncRelayCommand(
            () => _controller.WriteOperationModeAsync(RefId, OperationModeTarget.Operator, CancellationToken.None),
            () => _controller.CanWriteMode(RefId), _onError)));
        OperationModeOptions.Add(new ModeOptionViewModel("Auto", new AsyncRelayCommand(
            () => _controller.WriteOperationModeAsync(RefId, OperationModeTarget.Automatic, CancellationToken.None),
            () => _controller.CanWriteMode(RefId), _onError)));

        SourceModeOptions.Add(new ModeOptionViewModel("Int", new AsyncRelayCommand(
            () => _controller.WriteSourceModeAsync(RefId, SourceModeTarget.Internal, CancellationToken.None),
            () => _controller.CanWriteMode(RefId), _onError)));
        SourceModeOptions.Add(new ModeOptionViewModel("Ext", new AsyncRelayCommand(
            () => _controller.WriteSourceModeAsync(RefId, SourceModeTarget.External, CancellationToken.None),
            () => _controller.CanWriteMode(RefId), _onError)));
    }

    private void UpdateCommandSurface(ServiceSnapshot snapshot)
    {
        foreach (var button in Commands)
        {
            button.DisabledReasonText = DescribeDisabledReason(snapshot, button.ServiceCommand);
            button.Command.RaiseCanExecuteChanged();
        }

        foreach (var option in Procedures) option.Select.RaiseCanExecuteChanged();

        OperationModeOptions[0].IsActive = snapshot.OperationMode.Active == "Off";
        OperationModeOptions[1].IsActive = snapshot.OperationMode.Active == "Operator";
        OperationModeOptions[2].IsActive = snapshot.OperationMode.Active == "Automatic";
        SourceModeOptions[0].IsActive = snapshot.SourceMode.Active == "Int";
        SourceModeOptions[1].IsActive = snapshot.SourceMode.Active == "Ext";
        foreach (var option in OperationModeOptions.Concat(SourceModeOptions)) option.Select.RaiseCanExecuteChanged();
    }

    private string? DescribeDisabledReason(ServiceSnapshot snapshot, ServiceCommand command)
    {
        if (_controller.Armed != ArmedState.Control)
            return "Panel is in Monitor mode — switch to Control to issue commands.";
        if (snapshot.CommandEn is not { } permissions || !permissions.Permits(command))
            return "The PEA does not permit this right now.";
        if (snapshot.OperationMode.Active != "Operator")
            return "The PEA is in Automatic mode — switch to Operator.";
        if (!_controller.CanIssueCommand(RefId, command))
            return "The connection is stale or lost.";
        return null;
    }

    private static string DescribeState(ServiceSnapshot snapshot) => snapshot.State?.DisplayName ?? "—";

    private static string DescribeProcedure(ServiceModel service, ServiceSnapshot snapshot)
    {
        var procedureName = snapshot.Procedure.CurrentId is { } currentId
            ? service.Procedures.FirstOrDefault(p => p.ProcedureId == currentId)?.Name
            : null;
        return $"cur {AsText(snapshot.Procedure.CurrentId)} / req {AsText(snapshot.Procedure.RequestedId)}"
            + (procedureName is null ? string.Empty : $"   {procedureName}");
    }

    private static string AsText(int? value) => value?.ToString() ?? "—";

    /// <summary><paramref name="options"/> pairs the underlying value name (matched against
    /// <see cref="ModeSnapshot.Active"/>) with its display label, since the mock abbreviates
    /// "Operator"/"Automatic" to "Oper"/"Auto".</summary>
    private static string DescribeMode(ModeSnapshot mode, params (string Value, string Label)[] options) =>
        string.Join(" | ", options.Select(o => o.Value == mode.Active ? $"({o.Label})" : o.Label));
}
