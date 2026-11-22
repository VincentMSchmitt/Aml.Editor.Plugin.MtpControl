using System.Windows;
using System.Windows.Media;
using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Controls;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>
/// One box of the state machine. Holds no rules of its own: <see cref="Update"/> takes a
/// <see cref="StateBox"/> decided in Core and turns it into brushes and a command. Everything
/// testable lives on the other side of that boundary.
/// </summary>
public sealed class StateBoxViewModel : ViewModelBase
{
    private readonly Func<ServiceCommand, Task> _execute;
    private readonly Action<Exception> _onError;

    /// <summary>Resolves a resource key against the panel's own scope. It cannot be
    /// <c>Application.Current.TryFindResource</c>: <see cref="Theming.StatusBrushes.ApplyTo"/>
    /// writes into <c>PluginView.Resources</c>, which the application never sees, so every
    /// semantic key would fall through to transparent and the coloured boxes would render as
    /// invisible labels on nothing. Only the MahApps keys would have survived, because the host
    /// application owns those.</summary>
    private readonly Func<string, Brush?> _resolveBrush;

    /// <summary>Why this box's command is refused right now, asked of the owning detail rather
    /// than answered from a hardcoded string here — spec §4.5 wants the same reason the rest of
    /// the panel gives, which distinguishes Monitor mode from Automatic mode from a refusing
    /// <c>CommandEn</c>.</summary>
    private readonly Func<ServiceCommand, string?> _describeDisabledReason;

    private StateBox _box;

    /// <summary>Creates the box for one state of the machine.</summary>
    /// <param name="state">The state this box represents.</param>
    /// <param name="execute">Issues a command when a clickable box is clicked.</param>
    /// <param name="onError">Receives any exception issuing a command throws.</param>
    /// <param name="resolveBrush">Resolves a theme brush by key, so the box follows the host's theme.</param>
    /// <param name="describeDisabledReason">Explains why the box is not clickable, for its tooltip.</param>
    public StateBoxViewModel(ServiceStateValue state,
                             Func<ServiceCommand, Task> execute,
                             Action<Exception> onError,
                             Func<string, Brush?> resolveBrush,
                             Func<ServiceCommand, string?> describeDisabledReason)
    {
        State = state;
        _execute = execute;
        _onError = onError;
        _resolveBrush = resolveBrush;
        _describeDisabledReason = describeDisabledReason;

        var (x, y) = StateMachineLayout.PositionOf(state);
        X = x;
        Y = y;
        IsTransient = ServiceStateMachine.IsTransient(state);
        _box = new StateBox(state, state.ToString().ToUpperInvariant(),
                            StateBoxKind.StateName, ServiceCommand.None, false);

        Invoke = new AsyncRelayCommand(
            () => _execute(_box.Command), () => _box.IsClickable, _onError);
    }

    /// <summary>The state this box represents.</summary>
    public ServiceStateValue State { get; }
    /// <summary>The box's horizontal position on the diagram canvas.</summary>
    public double X { get; }
    /// <summary>The box's vertical position on the diagram canvas.</summary>
    public double Y { get; }
    /// <summary>Whether this state is one the PEA leaves on its own, with no operator involvement.</summary>
    public bool IsTransient { get; }
    /// <summary>Issues this box's command. Disabled unless the box is clickable.</summary>
    public AsyncRelayCommand Invoke { get; }

    /// <summary>The box's caption: a state name, or the command word that leads here.</summary>
    public string Label => _box.Label;
    /// <summary>Whether this box is a command the operator can click.</summary>
    public bool IsClickable => _box.IsClickable;

    /// <summary>The non-transient state an enabled command settles into (spec §4.5). The view
    /// dashes this box's outline finely — "where do I end up" answered without a label. Only ever
    /// true on an unreachable-state-name box, and only while the command surface is live.</summary>
    public bool IsRestingDestination => _box.IsRestingDestination;

    /// <summary>The box's tooltip: what it does, or why it cannot be clicked.</summary>
    public string? ToolTip => _box.Kind switch
    {
        StateBoxKind.CommandRefused =>
            _describeDisabledReason(_box.Command) ?? "The PEA does not permit this right now.",
        StateBoxKind.CommandDisruptive => $"{_box.Label} — you will be asked to confirm.",
        StateBoxKind.Active => "Current state.",
        _ => null,
    };

    /// <summary>The box's fill brush, resolved from the host's theme.</summary>
    public Brush Fill => Resource(_box.Kind switch
    {
        StateBoxKind.Active => CategoryBackgroundKey(ActiveCategory),
        // Coloured by where the command leads, not by whether it is disruptive: Pause and Hold
        // share Pause/Held's amber, Start shares Execute's green, and Stop and Abort share
        // Aborted's red (Stopping/Stopped are Error-category everywhere, not just here).
        StateBoxKind.CommandDisruptive or StateBoxKind.Command =>
            CategoryBackgroundKey(_box.DiagramCategory ?? StateCategory.Unknown),
        _ => "MahApps.Brushes.ThemeBackground",
    });

    /// <summary>The box's border brush, resolved from the host's theme.</summary>
    public Brush Stroke => Resource(_box.Kind switch
    {
        StateBoxKind.Active => CategoryBrushKey(ActiveCategory),
        StateBoxKind.CommandDisruptive or StateBoxKind.Command =>
            CategoryBrushKey(_box.DiagramCategory ?? StateCategory.Unknown),
        StateBoxKind.CommandRefused => Theming.StatusBrushes.RefusedBorder,
        // The dashed "where do I end up" outline: same category brush as the command that leads
        // here, so e.g. EXECUTE dashes green while IDLE is active, matching START's own colour.
        StateBoxKind.StateNameUnreachable when _box.IsRestingDestination =>
            CategoryBrushKey(_box.DiagramCategory ?? StateCategory.Unknown),
        // not MahApps.Brushes.Gray5: it is #B9B9B9 in *both* themes, so the outline that carries
        // 15 of the 16 boxes in Monitor measures 1.96 on a white host — under §5.4's 3.0 graphics
        // floor, and the value the approved mockup strokes these boxes with is #858585 anyway.
        _ => Theming.StatusBrushes.OutlineSubtle,
    });

    /// <summary>The box's border thickness; the active state is drawn thicker.</summary>
    public double StrokeThickness => _box.Kind switch
    {
        StateBoxKind.Active => 1.8,
        StateBoxKind.Command or StateBoxKind.CommandDisruptive => 1.5,
        StateBoxKind.StateNameUnreachable when _box.IsRestingDestination => 1.0,
        _ => 0.9,
    };

    /// <summary>The caption's brush, resolved from the host's theme.</summary>
    public Brush TextBrush => Resource(_box.Kind switch
    {
        StateBoxKind.Active => CategoryForegroundKey(ActiveCategory),
        StateBoxKind.CommandDisruptive or StateBoxKind.Command =>
            CategoryForegroundKey(_box.DiagramCategory ?? StateCategory.Unknown),
        StateBoxKind.CommandRefused => Theming.StatusBrushes.RefusedForeground,
        StateBoxKind.StateNameUnreachable when _box.IsRestingDestination =>
            CategoryForegroundKey(_box.DiagramCategory ?? StateCategory.Unknown),
        StateBoxKind.StateNameUnreachable => Theming.StatusBrushes.UnreachableForeground,
        // Monitor's state names are *not* muted — §4.4 keeps them at full neutral strength, because
        // Monitor is the read-only view in its own right, not a dimmed preview of Control.
        _ => "MahApps.Brushes.Text",
    });

    /// <summary>Bold for the active state and for anything actionable — the same emphasis the
    /// active state already uses, rather than a new visual idiom. A refused command stays bold:
    /// it is still the command word, and §4.5 wants it read as one.</summary>
    public FontWeight FontWeight =>
        _box.Kind is StateBoxKind.StateName or StateBoxKind.StateNameUnreachable
            ? FontWeights.Normal
            : FontWeights.Bold;

    /// <summary>Set by <see cref="StateMachineViewModel"/> from the category of the live snapshot;
    /// only meaningful while this box is the active one.</summary>
    public StateCategory ActiveCategory { get; set; } = StateCategory.Unknown;

    // Shared by the Active box (keyed off the live ActiveCategory) and by every command /
    // resting-destination box (keyed off StateBox.DiagramCategory) — one palette, two callers.
    private static string CategoryBrushKey(StateCategory category) => category switch
    {
        StateCategory.Idle => Theming.StatusBrushes.StateIdle,
        StateCategory.Active => Theming.StatusBrushes.StateActive,
        StateCategory.PausedOrHeld => Theming.StatusBrushes.StatePausedOrHeld,
        StateCategory.Error => Theming.StatusBrushes.StateError,
        _ => Theming.StatusBrushes.StateUnknown,
    };

    private static string CategoryBackgroundKey(StateCategory category) => category switch
    {
        StateCategory.Active => Theming.StatusBrushes.ChannelFreeBackground,
        StateCategory.Error => Theming.StatusBrushes.ErrorBackground,
        StateCategory.PausedOrHeld => Theming.StatusBrushes.ArmedBackground,
        _ => Theming.StatusBrushes.StateNeutralBackground,
    };

    /// <summary>The active box's *text*, which is not the dot colour. The dot tokens answer to the
    /// 3.0 graphics floor against the panel; the label sits on the category's own fill and answers
    /// to 4.5 — State.Error #D0284C on Error.Background #FFCAD5 measures 3.58, which is precisely
    /// the pairing spec §5.3 rejects and the reason each composite ships a Foreground.</summary>
    private static string CategoryForegroundKey(StateCategory category) => category switch
    {
        StateCategory.Active => Theming.StatusBrushes.ChannelFreeForeground,
        StateCategory.Error => Theming.StatusBrushes.ErrorForeground,
        StateCategory.PausedOrHeld => Theming.StatusBrushes.ArmedForeground,
        _ => Theming.StatusBrushes.StateNeutralForeground,
    };

    /// <summary>Updates the box in place from a freshly projected one.</summary>
    /// <param name="box">The projection to adopt.</param>
    public void Update(StateBox box)
    {
        _box = box;
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(IsClickable));
        OnPropertyChanged(nameof(IsRestingDestination));
        OnPropertyChanged(nameof(ToolTip));
        OnPropertyChanged(nameof(StrokeThickness));
        OnPropertyChanged(nameof(FontWeight));
        RefreshBrushes();
        Invoke.RaiseCanExecuteChanged();
    }

    /// <summary>The brushes are resolved at get-time, so a theme change repaints nothing until
    /// the bindings are told to re-read. <c>PluginView.ApplyTheme</c> calls this after
    /// re-applying <see cref="Theming.StatusBrushes"/>.</summary>
    public void RefreshBrushes()
    {
        OnPropertyChanged(nameof(Fill));
        OnPropertyChanged(nameof(Stroke));
        OnPropertyChanged(nameof(TextBrush));
    }

    private Brush Resource(string key) => _resolveBrush(key) ?? Brushes.Transparent;
}
