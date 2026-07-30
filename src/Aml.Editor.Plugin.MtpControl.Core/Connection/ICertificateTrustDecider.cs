namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// Decides whether to trust a server certificate. Implemented by the WPF shell as a modal prompt
/// once a window exists; until then, by deterministic test doubles.
///
/// Core deliberately ships no auto-accepting default: silently trusting an unknown server is the
/// failure mode this interface exists to prevent.
/// </summary>
public interface ICertificateTrustDecider
{
    Task<CertificateTrustDecision> DecideAsync(CertificateInfo certificate, CancellationToken ct);
}
