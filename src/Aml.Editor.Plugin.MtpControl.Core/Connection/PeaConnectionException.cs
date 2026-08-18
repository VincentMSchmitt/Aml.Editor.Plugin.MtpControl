namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>Connect failed. Carries the phase, so the message implies a remedy (parent §8).</summary>
public sealed class PeaConnectionException(
    ConnectionPhase phase, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public ConnectionPhase Phase { get; } = phase;
}
