namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>Connect failed. Carries the phase, so the message implies a remedy (parent §8).</summary>
public sealed class PeaConnectionException(
    ConnectionPhase phase, string message, Exception? innerException = null, bool isRetryable = true)
    : Exception(message, innerException)
{
    /// <summary>Which stage of connecting failed, so the message can imply a remedy.</summary>
    public ConnectionPhase Phase { get; } = phase;

    /// <summary>
    /// Whether another attempt could succeed. False when the cause stays the same until the user changes
    /// something, so retrying only delays the message.
    /// </summary>
    public bool IsRetryable { get; } = isRetryable;
}
