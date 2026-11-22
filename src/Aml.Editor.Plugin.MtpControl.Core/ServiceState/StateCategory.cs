namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// Coarse grouping a service's current state falls into, driving the colour of its status dot.
/// Presentation only — no control decision is ever made from the category, always from the
/// state itself and the live <c>CommandEn</c> mask.
/// </summary>
public enum StateCategory
{
    /// <summary>At rest and safe — idle, stopped or completed.</summary>
    Idle,

    /// <summary>Running or transitioning under its own control.</summary>
    Active,

    /// <summary>Suspended, by the operator or by the process, and resumable.</summary>
    PausedOrHeld,

    /// <summary>Aborted or aborting — needs operator attention.</summary>
    Error,

    /// <summary>No state reported, or one outside the standard's set.</summary>
    Unknown
}
