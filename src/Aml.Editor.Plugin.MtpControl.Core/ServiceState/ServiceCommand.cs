namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// Commands writable to a service's <c>CommandOp</c> variable, and the bit layout of its
/// <c>CommandEn</c> permission mask. Values are fixed by VDI/VDE/NAMUR 2658 Blatt 4.
/// </summary>
[Flags]
public enum ServiceCommand : uint
{
    /// <summary>No command. Also the empty <c>CommandEn</c> mask, meaning nothing is permitted.</summary>
    None = 0,

    /// <summary>Clears a completed or aborted service back to Idle.</summary>
    Reset = 2,

    /// <summary>Starts the selected procedure.</summary>
    Start = 4,

    /// <summary>Stops the service, holding position.</summary>
    Stop = 8,

    /// <summary>Holds the service on a process condition.</summary>
    Hold = 16,

    /// <summary>Releases a hold.</summary>
    Unhold = 32,

    /// <summary>Pauses at the operator's request.</summary>
    Pause = 64,

    /// <summary>Resumes from a pause.</summary>
    Resume = 128,

    /// <summary>Aborts the run. The most disruptive command offered.</summary>
    Abort = 256,

    /// <summary>Restarts the procedure from the beginning.</summary>
    Restart = 512,

    /// <summary>Ends the run normally, moving to Completed.</summary>
    Complete = 1024
}

/// <summary>Helpers over <see cref="ServiceCommand"/>.</summary>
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
