namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>Connect failed. Carries the phase, so the message implies a remedy (parent §8).</summary>
public sealed class PeaConnectionException(
    ConnectionPhase phase, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    /// <summary>Which stage of connecting failed, so the message can imply a remedy.</summary>
    public ConnectionPhase Phase { get; } = phase;
}
