namespace Aml.Editor.Plugin.MtpControl.Core.Settings;

/// <summary>
/// This plugin's persisted behaviour. Connection, security and subscription settings arrive in a
/// later plan; only what earlier phases need is declared here, so the file has no dead fields.
/// </summary>
public sealed class PluginSettings
{
    /// <summary>Extract a picked container's embedded .aml and hand it to the editor on open.</summary>
    public bool OpenAmlInEditor { get; set; } = true;

    /// <summary>Write an edited endpoint back into the MTP. Spec §6.3.</summary>
    public bool WriteEndpointToMtp { get; set; } = true;

    /// <summary>Start the panel in Monitor rather than Control mode. Spec §7.4.</summary>
    public bool StartInMonitorMode { get; set; } = true;

    /// <summary>Ask before Stop/Abort/Hold. No Settings-window toggle exists yet (phase 7) — this
    /// is honored from the moment it's loaded, same as StartInMonitorMode.</summary>
    public bool ConfirmDisruptiveCommands { get; set; } = true;
}
