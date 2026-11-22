namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>What the user (or a headless decider) decided about a server certificate.</summary>
public enum CertificateTrustDecision
{
    /// <summary>Fail the connection; the certificate lands in the rejected store.</summary>
    Reject,

    /// <summary>Trust for this session only. Nothing is written to the trusted store.</summary>
    AcceptOnce,

    /// <summary>Write to the trusted-peer store; never prompt for this certificate again.</summary>
    TrustPermanently
}
