namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// What a trust prompt needs to show. Deliberately not an X509Certificate2: the decider's job is to
/// present facts and return a verdict, not to manipulate the certificate.
/// </summary>
public sealed record CertificateInfo(
    string Subject, string Issuer, string Thumbprint, DateTime NotBefore, DateTime NotAfter)
{
    /// <summary>Whether the certificate is inside its validity window right now.</summary>
    public bool IsCurrentlyValid =>
        DateTime.Now >= NotBefore && DateTime.Now <= NotAfter;
}
