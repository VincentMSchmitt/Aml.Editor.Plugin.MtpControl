using Aml.Editor.Plugin.MtpControl.Core.Connection;

namespace Aml.Editor.Plugin.MtpControl.Trust;

/// <summary>
/// Always rejects. The certificate-trust modal is a later phase (design spec §2.6); until it
/// exists, this is the one honest outcome available. <see cref="ICertificateTrustDecider"/>
/// documents that Core ships no auto-accepting default — this does not add one either.
/// </summary>
public sealed class RejectingTrustDecider : ICertificateTrustDecider
{
    /// <inheritdoc />
    public Task<CertificateTrustDecision> DecideAsync(CertificateInfo certificate, CancellationToken ct) =>
        Task.FromResult(CertificateTrustDecision.Reject);
}
