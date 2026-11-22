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

    /// <summary>A connect attempt is in flight.</summary>
    Connecting,

    /// <summary>Connected to the PEA, with live data flowing.</summary>
    Connected,

    /// <summary>The most recent connect attempt failed. Still has a loaded document — Connect can be retried.</summary>
    Faulted
}
