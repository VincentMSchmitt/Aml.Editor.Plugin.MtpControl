namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// <paramref name="Reason"/> is non-null when the transition was caused by a failure, so a panel
/// can show why without having caught the exception itself.
/// </summary>
public sealed class ConnectionStateChangedEventArgs(ConnectionState state, string? reason = null)
    : EventArgs
{
    public ConnectionState State { get; } = state;

    public string? Reason { get; } = reason;
}
