namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// Values of a service's <c>StateCur</c> variable, fixed by VDI/VDE/NAMUR 2658 Blatt 4.
/// Named <c>ServiceStateValue</c> rather than <c>ServiceState</c> because the enclosing namespace
/// is already <c>ServiceState</c>.
/// </summary>
[Flags]
public enum ServiceStateValue : uint
{
    Undefined = 0,
    Stopped = 4,
    Starting = 8,
    Idle = 16,
    Paused = 32,
    Execute = 64,
    Stopping = 128,
    Aborting = 256,
    Aborted = 512,
    Holding = 1024,
    Held = 2048,
    Unholding = 4096,
    Pausing = 8192,
    Resuming = 16384,
    Resetting = 32768,
    Completing = 65536,
    Completed = 131072
}
