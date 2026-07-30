using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>Connect failed. Carries the phase, so the message implies a remedy (parent §8).</summary>
public sealed class PeaConnectionException(
    ConnectionPhase phase, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public ConnectionPhase Phase { get; } = phase;
}

/// <summary>The trust decider declined the server's certificate.</summary>
public sealed class CertificateRejectedException(string subject, string thumbprint)
    : Exception($"The server certificate was rejected. Subject: {subject}, thumbprint: {thumbprint}.")
{
    public string Subject { get; } = subject;

    public string Thumbprint { get; } = thumbprint;
}

/// <summary>
/// A write was attempted that the panel should already have prevented — here, to a node whose MTP
/// Access byte lacks the write bit. A guard against a caller bug, not a user-facing path.
/// </summary>
public sealed class CommandNotPermittedException(string message) : Exception(message);

/// <summary>The server returned a Bad status for a write.</summary>
public sealed class CommandRejectedException(StatusCode status, string message) : Exception(message)
{
    public StatusCode Status { get; } = status;
}
