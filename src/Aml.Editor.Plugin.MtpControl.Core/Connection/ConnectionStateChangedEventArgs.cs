namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// <see cref="Reason"/> is non-null when the transition was caused by a failure, so a panel
/// can show why without having caught the exception itself.
/// </summary>
public sealed class ConnectionStateChangedEventArgs(ConnectionState state, string? reason = null)
    : EventArgs
{
    /// <summary>The state just moved into.</summary>
    public ConnectionState State { get; } = state;

    /// <summary>Why, when the move was caused by a failure; null for an ordinary transition.</summary>
    public string? Reason { get; } = reason;
}
