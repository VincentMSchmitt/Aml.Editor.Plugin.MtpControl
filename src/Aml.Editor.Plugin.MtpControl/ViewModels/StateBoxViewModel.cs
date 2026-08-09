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

    public ServiceStateValue State { get; }
    public double X { get; }
    public double Y { get; }
    public bool IsTransient { get; }
    public AsyncRelayCommand Invoke { get; }

    public string Label => _box.Label;
    public bool IsClickable => _box.IsClickable;

    /// <summary>The non-transient state an enabled command settles into (spec §4.5). The view
    /// dashes this box's outline finely — "where do I end up" answered without a label. Only ever
    /// true on an unreachable-state-name box, and only while the command surface is live.</summary>
    public bool IsRestingDestination => _box.IsRestingDestination;

    public string? ToolTip => _box.Kind switch
    {
        StateBoxKind.CommandRefused =>
            _describeDisabledReason(_box.Command) ?? "The PEA does not permit this right now.",
        StateBoxKind.CommandDisruptive => $"{_box.Label} — you will be asked to confirm.",
        StateBoxKind.Active => "Current state.",
        _ => null,
    };

    public Brush Fill => Resource(_box.Kind switch
    {
        StateBoxKind.Active => CategoryBackgroundKey,
        StateBoxKind.CommandDisruptive => Theming.StatusBrushes.ArmedBackground,
        // not MahApps.Brushes.Accent4: that is the host accent at 20%, and the editor's own cyan
        // over white measures 2.69 (spec §5.1), so accent-on-Accent4 lands around 2.5 as text.
        StateBoxKind.Command => Theming.StatusBrushes.CommandBackground,
        _ => "MahApps.Brushes.ThemeBackground",
    });

    public Brush Stroke => Resource(_box.Kind switch
    {
        StateBoxKind.Active => CategoryBrushKey,
        StateBoxKind.CommandDisruptive => Theming.StatusBrushes.ArmedForeground,
        StateBoxKind.Command => Theming.StatusBrushes.CommandBorder,
        StateBoxKind.CommandRefused => Theming.StatusBrushes.RefusedBorder,
        StateBoxKind.StateNameUnreachable when _box.IsRestingDestination =>
            Theming.StatusBrushes.RestingBorder,
        _ => "MahApps.Brushes.Gray5",
    });

    public double StrokeThickness => _box.Kind switch
    {
        StateBoxKind.Active => 1.8,
        StateBoxKind.Command or StateBoxKind.CommandDisruptive => 1.5,
        StateBoxKind.StateNameUnreachable when _box.IsRestingDestination => 1.0,
        _ => 0.9,
    };

    public Brush TextBrush => Resource(_box.Kind switch
    {
        StateBoxKind.Active => CategoryForegroundKey,
        StateBoxKind.CommandDisruptive => Theming.StatusBrushes.ArmedForeground,
        StateBoxKind.Command => Theming.StatusBrushes.CommandForeground,
        StateBoxKind.CommandRefused => Theming.StatusBrushes.RefusedForeground,
        StateBoxKind.StateNameUnreachable when _box.IsRestingDestination =>
            Theming.StatusBrushes.RestingForeground,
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

    private string CategoryBrushKey => ActiveCategory switch
    {
        StateCategory.Idle => Theming.StatusBrushes.StateIdle,
        StateCategory.Active => Theming.StatusBrushes.StateActive,
        StateCategory.PausedOrHeld => Theming.StatusBrushes.StatePausedOrHeld,
        StateCategory.Error => Theming.StatusBrushes.StateError,
        _ => Theming.StatusBrushes.StateUnknown,
    };

    private string CategoryBackgroundKey => ActiveCategory switch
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
    private string CategoryForegroundKey => ActiveCategory switch
    {
        StateCategory.Active => Theming.StatusBrushes.ChannelFreeForeground,
        StateCategory.Error => Theming.StatusBrushes.ErrorForeground,
        StateCategory.PausedOrHeld => Theming.StatusBrushes.ArmedForeground,
        _ => Theming.StatusBrushes.StateNeutralForeground,
    };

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
