namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// Coarse grouping a service's current state falls into, driving the colour of its status dot.
/// Presentation only — no control decision is ever made from the category, always from the
/// state itself and the live <c>CommandEn</c> mask.
/// </summary>
public enum StateCategory
{
    Idle,
    Active,
    PausedOrHeld,
    Error,
    Unknown
}
