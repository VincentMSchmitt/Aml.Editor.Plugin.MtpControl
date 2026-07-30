namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

public enum ConnectionState
{
    Disconnected,
    Connecting,
    Connected,

    /// <summary>A live session dropped and the SDK's reconnect handler is recovering it.</summary>
    Reconnecting,

    /// <summary>The initial-connect retry loop gave up. Distinct from a runtime drop.</summary>
    Faulted
}
