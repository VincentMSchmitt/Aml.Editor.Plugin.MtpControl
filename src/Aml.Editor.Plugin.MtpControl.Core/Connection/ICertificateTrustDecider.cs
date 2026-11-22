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
    /// <summary>Decides what to do about a server certificate that is not already trusted.</summary>
    /// <param name="certificate">The facts to present to the user.</param>
    /// <param name="ct">Cancels the decision; a cancelled decision must fail closed.</param>
    /// <returns>Reject, accept for this session, or trust permanently.</returns>
    Task<CertificateTrustDecision> DecideAsync(CertificateInfo certificate, CancellationToken ct);
}
