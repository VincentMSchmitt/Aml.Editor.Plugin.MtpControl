using System.Windows;
using System.Windows.Threading;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Views;

namespace Aml.Editor.Plugin.MtpControl.Trust;

/// <summary>
/// Shows <see cref="CertificateTrustPromptWindow"/> on the UI thread and returns its decision.
/// <c>PeaConnection.OnCertificateValidation</c> awaits this via <c>GetAwaiter().GetResult()</c> on
/// a background connect thread, because the OPC UA SDK's certificate-validation event is
/// synchronous with no async form (docs/known-gaps.md). Calling
/// <see cref="Dispatcher.Invoke(Action)"/> — synchronous, not <c>BeginInvoke</c> — blocks that
/// background thread while the dialog is shown on the UI thread, which is correct: the UI thread
/// itself is never blocked on itself, since <c>Invoke</c> called from a non-UI thread just queues
/// and waits.
/// </summary>
public sealed class WpfCertificateTrustDecider(Dispatcher dispatcher) : ICertificateTrustDecider
{
    /// <inheritdoc />
    public Task<CertificateTrustDecision> DecideAsync(CertificateInfo certificate, CancellationToken ct)
    {
        try
        {
            var decision = CertificateTrustDecision.Reject;
            dispatcher.Invoke(() =>
            {
                var main = Application.Current?.MainWindow;
                var window = new CertificateTrustPromptWindow(certificate)
                {
                    Owner = main is { IsLoaded: true } ? main : null
                };
                window.ShowDialog();
                decision = window.Decision;
            });
            return Task.FromResult(decision);
        }
        catch (Exception)
        {
            // Fail closed: ICertificateTrustDecider ships no auto-accepting default, and neither
            // does a decider that couldn't even show its own prompt.
            return Task.FromResult(CertificateTrustDecision.Reject);
        }
    }
}
