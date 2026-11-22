namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>The trust decider declined the server's certificate.</summary>
public sealed class CertificateRejectedException(string subject, string thumbprint)
    : Exception($"The server certificate was rejected. Subject: {subject}, thumbprint: {thumbprint}.")
{
    /// <summary>The rejected certificate's subject, for display and logging.</summary>
    public string Subject { get; } = subject;

    /// <summary>The rejected certificate's thumbprint — the value that identifies it in the stores.</summary>
    public string Thumbprint { get; } = thumbprint;
}
