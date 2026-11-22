namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>Where the OPC UA session to the PEA currently stands.</summary>
public enum ConnectionState
{
    /// <summary>No session, by choice or because none has been attempted.</summary>
    Disconnected,

    /// <summary>A connect attempt is in flight, including its retry schedule.</summary>
    Connecting,

    /// <summary>A live session with subscriptions running.</summary>
    Connected,

    /// <summary>A live session dropped and the SDK's reconnect handler is recovering it.</summary>
    Reconnecting,

    /// <summary>The initial-connect retry loop gave up. Distinct from a runtime drop.</summary>
    Faulted
}
