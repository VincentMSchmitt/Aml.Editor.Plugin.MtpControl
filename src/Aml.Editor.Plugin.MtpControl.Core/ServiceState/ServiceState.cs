namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// Values of a service's <c>StateCur</c> variable, fixed by VDI/VDE/NAMUR 2658 Blatt 4.
/// Named <c>ServiceStateValue</c> rather than <c>ServiceState</c> because the enclosing namespace
/// is already <c>ServiceState</c>.
/// </summary>
[Flags]
public enum ServiceStateValue : uint
{
    /// <summary>No state reported yet, or a value the standard does not define.</summary>
    Undefined = 0,

    /// <summary>Stopped and holding position. Reachable from almost anywhere via Stop.</summary>
    Stopped = 4,

    /// <summary>Transitioning into <see cref="Execute"/>. Automatic; never offered as a command.</summary>
    Starting = 8,

    /// <summary>Ready and waiting to be started.</summary>
    Idle = 16,

    /// <summary>Paused at the operator's request; Resume returns it to <see cref="Execute"/>.</summary>
    Paused = 32,

    /// <summary>Running its selected procedure.</summary>
    Execute = 64,

    /// <summary>Transitioning into <see cref="Stopped"/>. Automatic.</summary>
    Stopping = 128,

    /// <summary>Transitioning into <see cref="Aborted"/>. Automatic.</summary>
    Aborting = 256,

    /// <summary>Aborted on fault or operator command; needs Reset before it can run again.</summary>
    Aborted = 512,

    /// <summary>Transitioning into <see cref="Held"/>, normally on a process condition. Automatic.</summary>
    Holding = 1024,

    /// <summary>Held by the process rather than the operator; Unhold resumes it.</summary>
    Held = 2048,

    /// <summary>Transitioning out of <see cref="Held"/>. Automatic.</summary>
    Unholding = 4096,

    /// <summary>Transitioning into <see cref="Paused"/>. Automatic.</summary>
    Pausing = 8192,

    /// <summary>Transitioning out of <see cref="Paused"/>. Automatic.</summary>
    Resuming = 16384,

    /// <summary>Clearing a completed or aborted run back to <see cref="Idle"/>. Automatic.</summary>
    Resetting = 32768,

    /// <summary>Transitioning into <see cref="Completed"/>. Automatic.</summary>
    Completing = 65536,

    /// <summary>Finished its procedure; needs Reset before it can run again.</summary>
    Completed = 131072
}
