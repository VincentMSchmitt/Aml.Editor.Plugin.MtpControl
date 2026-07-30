namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

public enum CertificateTrustDecision
{
    /// <summary>Fail the connection; the certificate lands in the rejected store.</summary>
    Reject,

    /// <summary>Trust for this session only. Nothing is written to the trusted store.</summary>
    AcceptOnce,

    /// <summary>Write to the trusted-peer store; never prompt for this certificate again.</summary>
    TrustPermanently
}
