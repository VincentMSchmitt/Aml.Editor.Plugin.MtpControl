namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// Commands writable to a service's <c>CommandOp</c> variable, and the bit layout of its
/// <c>CommandEn</c> permission mask. Values are fixed by VDI/VDE/NAMUR 2658 Blatt 4.
/// </summary>
[Flags]
public enum ServiceCommand : uint
{
    None = 0,
    Reset = 2,
    Start = 4,
    Stop = 8,
    Hold = 16,
    Unhold = 32,
    Pause = 64,
    Resume = 128,
    Abort = 256,
    Restart = 512,
    Complete = 1024
}

public static class ServiceCommands
{
    /// <summary>
    /// The only commands an operator may issue. Every other state transition — Resetting to Idle,
    /// Starting to Execute, Stopping to Stopped, Aborting to Aborted, Holding to Held, Pausing to
    /// Paused, Completing to Completed — happens automatically inside the PEA and must be
    /// displayed as a state, never offered as a button.
    /// </summary>
    public static IReadOnlyList<ServiceCommand> OperatorWritable { get; } =
    [
        ServiceCommand.Reset,
        ServiceCommand.Start,
        ServiceCommand.Stop,
        ServiceCommand.Hold,
        ServiceCommand.Unhold,
        ServiceCommand.Pause,
        ServiceCommand.Resume,
        ServiceCommand.Abort,
        ServiceCommand.Restart,
        ServiceCommand.Complete
    ];
}
