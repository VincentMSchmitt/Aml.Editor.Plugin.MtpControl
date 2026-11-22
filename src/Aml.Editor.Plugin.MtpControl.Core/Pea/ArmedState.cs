namespace Aml.Editor.Plugin.MtpControl.Core.Pea;

/// <summary>
/// Whether the panel may write to the PEA. Defaults to Monitor and drops back to it
/// automatically on disconnect, on a runtime connection-loss transition, or when a different
/// document loads — an armed panel can never be inherited by a new connection or survive a
/// dropout unnoticed (parent spec §7.4).
/// </summary>
public enum ArmedState
{
    /// <summary>Read-only. The default, and where every disconnect and document change returns to.</summary>
    Monitor,

    /// <summary>Armed for control: commands and mode writes are permitted.</summary>
    Control
}
