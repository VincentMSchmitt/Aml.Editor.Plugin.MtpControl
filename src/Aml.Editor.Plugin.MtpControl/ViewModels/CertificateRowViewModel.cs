using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.Connection;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>One row in the Certificate Manager's Trusted or Rejected list. <see cref="Promote"/>
/// is null for a trusted-list row — promoting an already-trusted certificate is meaningless.</summary>
public sealed class CertificateRowViewModel(CertificateInfo certificate, AsyncRelayCommand delete, AsyncRelayCommand? promote = null)
{
    public string Subject { get; } = certificate.Subject;

    public string Issuer { get; } = certificate.Issuer;

    public string Thumbprint { get; } = certificate.Thumbprint;

    public bool IsCurrentlyValid { get; } = certificate.IsCurrentlyValid;

    public AsyncRelayCommand Delete { get; } = delete;

    public AsyncRelayCommand? Promote { get; } = promote;
}
