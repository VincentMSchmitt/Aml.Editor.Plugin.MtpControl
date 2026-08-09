using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.Controls;

/// <summary>
/// Where each state sits on the machine's canvas. Five columns × five rows, matching
/// docs/design/panel-redesign/state-machine.html: EXECUTE under PAUSED, transient states in the
/// right column of each interrupt row, STOPPED and ABORTED under HELD.
///
/// Layout is a view concern and deliberately stays out of Core — Core decides what a box says, this
/// decides where it goes.
/// </summary>
internal static class StateMachineLayout
{
    internal const double BoxWidth = 50;
    internal const double BoxHeight = 20;
    internal const double CanvasWidth = 290;
    internal const double CanvasHeight = 178;

    private const double C0 = 0, C1 = 60, C2 = 120, C3 = 180, C4 = 240;
    private const double R0 = 2, R1 = 37, R2 = 72, R3 = 107, R4 = 142;

    private static readonly Dictionary<ServiceStateValue, (double X, double Y)> Positions = new()
    {
        [ServiceStateValue.Idle]       = (C0, R1),
        [ServiceStateValue.Resetting]  = (C0, R2),
        [ServiceStateValue.Resuming]   = (C1, R0),
        [ServiceStateValue.Starting]   = (C1, R1),
        [ServiceStateValue.Unholding]  = (C1, R2),
        [ServiceStateValue.Paused]     = (C2, R0),
        [ServiceStateValue.Execute]    = (C2, R1),
        [ServiceStateValue.Held]       = (C2, R2),
        [ServiceStateValue.Stopped]    = (C2, R3),
        [ServiceStateValue.Aborted]    = (C2, R4),
        [ServiceStateValue.Pausing]    = (C3, R0),
        [ServiceStateValue.Completing] = (C3, R1),
        [ServiceStateValue.Holding]    = (C3, R2),
        [ServiceStateValue.Stopping]   = (C3, R3),
        [ServiceStateValue.Aborting]   = (C3, R4),
        [ServiceStateValue.Completed]  = (C4, R1),
    };

    internal static (double X, double Y) PositionOf(ServiceStateValue state) =>
        Positions.TryGetValue(state, out var p) ? p : (0, 0);
}
