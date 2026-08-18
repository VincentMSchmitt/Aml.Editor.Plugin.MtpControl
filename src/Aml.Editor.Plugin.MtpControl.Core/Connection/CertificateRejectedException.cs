namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>The trust decider declined the server's certificate.</summary>
public sealed class CertificateRejectedException(string subject, string thumbprint)
    : Exception($"The server certificate was rejected. Subject: {subject}, thumbprint: {thumbprint}.")
{
    public string Subject { get; } = subject;

    public string Thumbprint { get; } = thumbprint;
}
