namespace Aml.Editor.Plugin.MtpControl.Core.Pea;

/// <summary>
/// Where <see cref="PeaController"/> is in its lifecycle. Distinct from
/// <c>Connection.ConnectionState</c>: this also tracks having no document loaded at all, a state
/// the connection layer has no concept of.
/// </summary>
public enum PeaControllerState
{
    /// <summary>No document loaded.</summary>
    Idle,

    /// <summary>A document is loaded and extracted, not connected.</summary>
    Extracted,

    Connecting,
    Connected,

    /// <summary>The most recent connect attempt failed. Still has a loaded document — Connect can be retried.</summary>
    Faulted
}
