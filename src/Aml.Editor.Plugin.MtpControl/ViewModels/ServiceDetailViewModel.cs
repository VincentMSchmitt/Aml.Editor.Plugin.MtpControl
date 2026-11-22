using System.Collections.ObjectModel;
using System.Windows.Media;
using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>The expanded body of a service row (spec §2.3): procedure, both mode segmented
/// controls with their channel chips, and the state machine. Mutable and updated in place by
/// <see cref="UpdateSnapshot"/> — <see cref="RefId"/> is how <see cref="PeaPanelViewModel"/>
/// decides whether to update this instance or replace it with a new one.
///
/// The six formatted strings this type used to expose are gone (spec §2.3): the string formatting
/// *was* the presentation logic, and it now lives in the template and its converters.</summary>
public sealed class ServiceDetailViewModel : ViewModelBase
{
    private readonly PeaController _controller;
    private readonly Func<ServiceCommand, string, string, bool> _confirmDisruptive;
    private readonly Action<Exception> _onError;

    private static readonly HashSet<ServiceCommand> ConfirmBeforeCommands =
        [ServiceCommand.Stop, ServiceCommand.Abort, ServiceCommand.Hold];

    /// <summary>The current state word, kept only for the confirmation prompt's wording. Not a
    /// bound property any more — the row already shows the state, and the state machine shows it
    /// again in place.</summary>
    private string _stateText = "—";

    /// <summary>The reading the rest of this type answers questions about — the state machine's
    /// per-box "why is this refused" tooltip is pulled lazily, long after
    /// <see cref="UpdateSnapshot"/> returned, so the snapshot has to outlive the call.</summary>
    private ServiceSnapshot _snapshot;

    private ProcedureOptionViewModel? _selectedProcedure;
    private bool _suppressProcedureWrite;

    /// <summary>Creates the detail pane for one service.</summary>
    /// <param name="service">The service's static model.</param>
    /// <param name="snapshot">Its current live readings.</param>
    /// <param name="controller">The controller every command and gate goes through.</param>
    /// <param name="confirmDisruptive">Asks the user to confirm a Stop, Abort or Hold.</param>
    /// <param name="onError">Receives any exception a command throws.</param>
    /// <param name="resolveBrush">Resolves a theme brush by key, for the state machine diagram.</param>
    public ServiceDetailViewModel(ServiceModel service, ServiceSnapshot snapshot, PeaController controller,
        Func<ServiceCommand, string, string, bool> confirmDisruptive, Action<Exception> onError,
        Func<string, Brush?> resolveBrush)
    {
        RefId = service.RefId;
        DisplayName = service.DisplayName;
        Service = service;
        _controller = controller;
        _confirmDisruptive = confirmDisruptive;
        _onError = onError;
        _snapshot = snapshot;

        Machine = new StateMachineViewModel(
            ExecuteCommandAsync, onError, resolveBrush, cmd => DescribeDisabledReason(_snapshot, cmd));

        BuildProcedures();
        BuildModeOptions();
        UpdateSnapshot(snapshot);
    }

    /// <summary>The service's reference id, unique within the MTP.</summary>
    public string RefId { get; }

    /// <summary>The service's name as shown in the pane's header.</summary>
    public string DisplayName { get; }

    internal ServiceModel Service { get; }

    /// <summary>The VDI 2658 machine, read-only under Monitor and the command surface under
    /// Control (spec §4).</summary>
    public StateMachineViewModel Machine { get; }

    /// <summary>Who holds write access to the operation mode. Drives the chip (§3.4).</summary>
    public ChannelAccess OperationChannel { get; private set; }

    /// <summary>Who currently holds write access to the source mode.</summary>
    public ChannelAccess SourceChannel { get; private set; }

    /// <summary>
    /// Whether the operation-mode segmented control accepts a click. Two independent conditions,
    /// and the second is easy to miss: §3.4 unlocks the control only for the Operator channel, and
    /// §3.3 additionally locks it whenever <see cref="ModeSnapshot.Active"/> is null — the PEA has
    /// either not reported yet or is reporting zero-or-many flags true at once. Writing a mode
    /// from a control whose current position is unknown is exactly the guess the whole panel
    /// refuses to make elsewhere.
    /// </summary>
    public bool IsOperationModeWritable { get; private set; }

    /// <summary>Whether the source-mode toggles should be enabled.</summary>
    public bool IsSourceModeWritable { get; private set; }

    /// <summary>Tooltip for the unrecognised-channel chip only — <c>null</c> in every other case,
    /// because the recognised chips' wording is static and lives in the template. Spec §3.4 wants
    /// the raw value recoverable for diagnosis without putting a hex code on the operator's
    /// surface, and <see cref="ChannelInfo.DisplayName"/> already formats it as
    /// <c>Unknown (0x07)</c>.</summary>
    public string? OperationChannelUnknownTooltip { get; private set; }

    /// <summary>Explains an unrecognised source-mode channel reading, or null when it decoded.</summary>
    public string? SourceChannelUnknownTooltip { get; private set; }

    /// <summary>Every procedure this service declares.</summary>
    public ObservableCollection<ProcedureOptionViewModel> Procedures { get; } = [];

    /// <summary>The Off/Oper/Auto toggles.</summary>
    public ObservableCollection<ModeOptionViewModel> OperationModeOptions { get; } = [];

    /// <summary>The Internal/External toggles.</summary>
    public ObservableCollection<ModeOptionViewModel> SourceModeOptions { get; } = [];

    /// <summary>Two-way bound to the procedure dropdown. The setter issues the write, so
    /// <see cref="UpdateSnapshot"/> must suppress it — otherwise every poll tick reporting the
    /// current procedure would echo straight back to the PEA as a command.</summary>
    public ProcedureOptionViewModel? SelectedProcedure
    {
        get => _selectedProcedure;
        set
        {
            if (!SetField(ref _selectedProcedure, value)) return;
            OnPropertyChanged(nameof(ShowProcedurePlaceholder));
            OnPropertyChanged(nameof(CurrentProcedureDisplayText));
            if (_suppressProcedureWrite || value is null) return;
            // The CanExecute gate is not decoration: WPF can move SelectedItem for reasons that
            // are not a user's choice, and PeaController would throw straight back out of a
            // property setter with no caller able to catch it.
            if (value.Select.CanExecute(null)) value.Select.Execute(null);
        }
    }

    /// <summary>Whether a procedure change may be offered right now.</summary>
    public bool CanWriteProcedure => _controller.CanWriteProcedure(RefId);

    /// <summary>Whether the panel is armed for Control. Drives the procedure control's two skins
    /// (spec request): an interactive dropdown under Control, a read-only lookalike under
    /// Monitor.</summary>
    public bool IsControlMode => _controller.Armed == ArmedState.Control;

    /// <summary>Whether the panel is read-only.</summary>
    public bool IsMonitorMode => !IsControlMode;

    /// <summary>Drives the "Select a Procedure..." watermark: shown only under Control while the
    /// PEA has no procedure current. Not gated on <see cref="CanWriteProcedure"/> — Off/Auto still
    /// shows the dropdown (disabled) with its placeholder, only Monitor swaps it out entirely.</summary>
    public bool ShowProcedurePlaceholder => IsControlMode && SelectedProcedure is null;

    /// <summary>The running procedure's name for Monitor's read-only skin — <c>0</c> is the MTP's
    /// reserved "no procedure selected" value, so an unmatched <see cref="SelectedProcedure"/>
    /// reads as <c>Unset</c> rather than blank.</summary>
    public string CurrentProcedureDisplayText => SelectedProcedure?.Name ?? "Unset";

    /// <summary>Re-projects the pane against a newer reading.</summary>
    /// <param name="snapshot">The service's latest live readings.</param>
    public void UpdateSnapshot(ServiceSnapshot snapshot)
    {
        _snapshot = snapshot;
        _stateText = snapshot.State?.DisplayName ?? "—";

        OperationChannel = ServiceRowProjection.AccessOf(snapshot.OperationMode.Channel);
        SourceChannel = ServiceRowProjection.AccessOf(snapshot.SourceMode.Channel);
        IsOperationModeWritable =
            OperationChannel == ChannelAccess.Yours && snapshot.OperationMode.Active is not null;
        IsSourceModeWritable =
            SourceChannel == ChannelAccess.Yours && snapshot.SourceMode.Active is not null;
        OperationChannelUnknownTooltip = UnknownChannelTooltip(snapshot.OperationMode.Channel);
        SourceChannelUnknownTooltip = UnknownChannelTooltip(snapshot.SourceMode.Channel);
        OnPropertyChanged(nameof(OperationChannel));
        OnPropertyChanged(nameof(SourceChannel));
        OnPropertyChanged(nameof(IsOperationModeWritable));
        OnPropertyChanged(nameof(IsSourceModeWritable));
        OnPropertyChanged(nameof(OperationChannelUnknownTooltip));
        OnPropertyChanged(nameof(SourceChannelUnknownTooltip));

        Machine.Update(
            snapshot.State?.Value,
            snapshot.State?.Category ?? StateCategory.Unknown,
            armed: _controller.Armed == ArmedState.Control,
            stale: snapshot.IsStale,
            permissions: snapshot.CommandEn,
            operationMode: snapshot.OperationMode.Active);

        UpdateCommandSurface(snapshot);

        // try/finally, not a bare pair of assignments: the setter raises PropertyChanged, and one
        // throwing handler anywhere in that fan-out would latch the flag on for good, silently
        // turning the dropdown read-only for the rest of the session.
        _suppressProcedureWrite = true;
        try
        {
            SelectedProcedure = Procedures.FirstOrDefault(
                p => p.ProcedureId == snapshot.Procedure.CurrentId);
        }
        finally
        {
            _suppressProcedureWrite = false;
        }

        OnPropertyChanged(nameof(CanWriteProcedure));
        OnPropertyChanged(nameof(IsControlMode));
        OnPropertyChanged(nameof(IsMonitorMode));
        OnPropertyChanged(nameof(ShowProcedurePlaceholder));
        OnPropertyChanged(nameof(CurrentProcedureDisplayText));
    }

    /// <summary>Carries <see cref="ChannelInfo.DisplayName"/>'s <c>Unknown (0xNN)</c> through to
    /// the chip, so the raw reading stays recoverable for diagnosis (§3.4).</summary>
    private static string? UnknownChannelTooltip(ChannelInfo? channel) =>
        channel is { IsRecognised: false } unrecognised
            ? $"Unrecognised channel value 0x{unrecognised.Value:X}. " +
              "The mapping is never guessed, so the control stays locked."
            : null;

    /// <summary>Every command path — a state-machine box under Control (spec §4.5) — funnels
    /// through here, so the disruptive-command confirmation cannot be bypassed by adding another
    /// caller.</summary>
    private async Task ExecuteCommandAsync(ServiceCommand command)
    {
        if (ConfirmBeforeCommands.Contains(command) && !_confirmDisruptive(command, _stateText, DisplayName))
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
        OperationModeOptions.Add(new ModeOptionViewModel("Operator", new AsyncRelayCommand(
            () => _controller.WriteOperationModeAsync(RefId, OperationModeTarget.Operator, CancellationToken.None),
            () => _controller.CanWriteMode(RefId), _onError)));
        OperationModeOptions.Add(new ModeOptionViewModel("Auto", new AsyncRelayCommand(
            () => _controller.WriteOperationModeAsync(RefId, OperationModeTarget.Automatic, CancellationToken.None),
            () => _controller.CanWriteMode(RefId), _onError)));

        SourceModeOptions.Add(new ModeOptionViewModel("Internal", new AsyncRelayCommand(
            () => _controller.WriteSourceModeAsync(RefId, SourceModeTarget.Internal, CancellationToken.None),
            () => _controller.CanWriteMode(RefId), _onError)));
        SourceModeOptions.Add(new ModeOptionViewModel("External", new AsyncRelayCommand(
            () => _controller.WriteSourceModeAsync(RefId, SourceModeTarget.External, CancellationToken.None),
            () => _controller.CanWriteMode(RefId), _onError)));
    }

    private void UpdateCommandSurface(ServiceSnapshot snapshot)
    {
        foreach (var option in Procedures) option.Select.RaiseCanExecuteChanged();

        OperationModeOptions[0].IsActive = snapshot.OperationMode.Active == "Off";
        OperationModeOptions[1].IsActive = snapshot.OperationMode.Active == "Operator";
        OperationModeOptions[2].IsActive = snapshot.OperationMode.Active == "Automatic";
        SourceModeOptions[0].IsActive = snapshot.SourceMode.Active == "Int";
        SourceModeOptions[1].IsActive = snapshot.SourceMode.Active == "Ext";
        foreach (var option in OperationModeOptions.Concat(SourceModeOptions)) option.Select.RaiseCanExecuteChanged();
    }

    /// <summary>The state machine's per-box refusal tooltip (spec §4.5) — the reason a command is
    /// refused is the same whether it was a button in the old row or a box in the machine, and it
    /// distinguishes the three causes an operator can actually act on.</summary>
    private string? DescribeDisabledReason(ServiceSnapshot snapshot, ServiceCommand command)
    {
        if (_controller.Armed != ArmedState.Control)
            return "Panel is in Monitor mode — switch to Control to issue commands.";
        if (snapshot.CommandEn is not { } permissions || !permissions.Permits(command))
            return "The PEA does not permit this right now.";
        // Reachable since the projection started refusing on operation mode too: a permissive
        // CommandEn under Automatic used to render a live, clickable box that WriteCommandAsync
        // then threw on. The wording names the mode actually read rather than assuming Automatic —
        // Off and "no reading yet" both land here and are not the same problem.
        if (snapshot.OperationMode.Active != StateMachineProjection.OperatorMode)
            return snapshot.OperationMode.Active is { } mode
                ? $"The PEA is in {mode} mode — switch to Operator."
                : "The PEA's operation mode is unknown — switch to Operator.";
        if (!_controller.CanIssueCommand(RefId, command))
            return "The connection is stale or lost.";
        return null;
    }
}
