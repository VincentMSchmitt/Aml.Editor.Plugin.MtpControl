using System.Windows;
using System.Windows.Media;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Theming;
using MahApps.Metro.Controls;

namespace Aml.Editor.Plugin.MtpControl.Views;

/// <summary>
/// The modal certificate-trust prompt (design spec §2.1). <see cref="Decision"/> is read by
/// <see cref="Trust.WpfCertificateTrustDecider"/> after <see cref="Window.ShowDialog()"/> returns.
/// Closing by any means other than the three buttons — Alt+F4, the title-bar X, <c>IsCancel</c>'s
/// Escape binding on Reject — leaves <see cref="Decision"/> at its default,
/// <see cref="CertificateTrustDecision.Reject"/>: a security decision left unanswered cannot mean
/// "proceed."
/// </summary>
public partial class CertificateTrustPromptWindow : MetroWindow
{
    /// <summary>What the user chose. Stays <c>Reject</c> unless they explicitly decide otherwise.</summary>
    public CertificateTrustDecision Decision { get; private set; } = CertificateTrustDecision.Reject;

    /// <summary>Creates the prompt for one server certificate.</summary>
    /// <param name="certificate">The facts to present to the user.</param>
    public CertificateTrustPromptWindow(CertificateInfo certificate)
    {
        InitializeComponent();
        WindowTheming.ApplyHostTheme(this);

        SubjectText.Text = certificate.Subject;
        IssuerText.Text = certificate.Issuer;
        ThumbprintText.Text = certificate.Thumbprint;

        var validityRange = $"{certificate.NotBefore:yyyy-MM-dd} to {certificate.NotAfter:yyyy-MM-dd}";
        if (certificate.IsCurrentlyValid)
        {
            ValidityText.Text = validityRange;
        }
        else
        {
            ValidityText.Text = $"{validityRange} — NOT CURRENTLY VALID";
            ValidityText.Foreground = Brushes.OrangeRed;
            ValidityText.FontWeight = FontWeights.Bold;
        }
    }

    private void OnRejectClick(object sender, RoutedEventArgs e)
    {
        Decision = CertificateTrustDecision.Reject;
        Close();
    }

    private void OnAcceptOnceClick(object sender, RoutedEventArgs e)
    {
        Decision = CertificateTrustDecision.AcceptOnce;
        Close();
    }

    private void OnTrustPermanentlyClick(object sender, RoutedEventArgs e)
    {
        Decision = CertificateTrustDecision.TrustPermanently;
        Close();
    }
}
