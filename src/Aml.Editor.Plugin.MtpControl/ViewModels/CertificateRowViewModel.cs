using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.Connection;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>One row in the Certificate Manager's Trusted or Rejected list. <see cref="Promote"/>
/// is null for a trusted-list row — promoting an already-trusted certificate is meaningless.</summary>
/// <param name="certificate">The certificate this row displays.</param>
/// <param name="delete">Removes it from whichever store it is in.</param>
/// <param name="promote">Moves it from rejected to trusted; null for a trusted-list row.</param>
public sealed class CertificateRowViewModel(CertificateInfo certificate, AsyncRelayCommand delete, AsyncRelayCommand? promote = null)
{
    /// <summary>Who the certificate was issued to.</summary>
    public string Subject { get; } = certificate.Subject;

    /// <summary>Who issued it.</summary>
    public string Issuer { get; } = certificate.Issuer;

    /// <summary>Its thumbprint — the value that identifies it in the stores.</summary>
    public string Thumbprint { get; } = certificate.Thumbprint;

    /// <summary>Whether it is inside its validity window right now.</summary>
    public bool IsCurrentlyValid { get; } = certificate.IsCurrentlyValid;

    /// <summary>Removes this certificate from its store.</summary>
    public AsyncRelayCommand Delete { get; } = delete;

    /// <summary>Promotes a rejected certificate to trusted. Null when it is already trusted.</summary>
    public AsyncRelayCommand? Promote { get; } = promote;
}
