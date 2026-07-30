using Aml.Editor.Plugin.MtpControl.Core.Connection;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

/// <summary>
/// Deterministic stand-ins for the WPF trust prompt, so all three outcomes of
/// <see cref="ICertificateTrustDecider"/> are testable without a human answering a dialog.
/// </summary>
internal sealed class FixedTrustDecider(CertificateTrustDecision decision) : ICertificateTrustDecider
{
    internal int Calls { get; private set; }

    internal CertificateInfo? LastSeen { get; private set; }

    public Task<CertificateTrustDecision> DecideAsync(CertificateInfo certificate, CancellationToken ct)
    {
        Calls++;
        LastSeen = certificate;
        return Task.FromResult(decision);
    }
}

internal static class TrustDeciders
{
    internal static FixedTrustDecider AlwaysTrust() => new(CertificateTrustDecision.TrustPermanently);

    internal static FixedTrustDecider AlwaysReject() => new(CertificateTrustDecision.Reject);

    internal static FixedTrustDecider TrustOnce() => new(CertificateTrustDecision.AcceptOnce);
}
