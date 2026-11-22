using System.Collections.ObjectModel;
using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.Trust;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>Loads the trusted/rejected lists once when the Certificate Manager opens, and again
/// after any promote/delete action — no file-watching, this is an inspection tool, not a live
/// dashboard (design spec §2.2).</summary>
public sealed class CertificateManagerViewModel : ViewModelBase
{
    private readonly CertificateTrustStore _store;
    private string? _errorText;

    /// <summary>Creates the tab over the certificate stores it manages.</summary>
    /// <param name="store">The trust store to read and modify.</param>
    public CertificateManagerViewModel(CertificateTrustStore store)
    {
        _store = store;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync, onError: ex => ErrorText = ex.Message);
        _ = RefreshAsync();
    }

    /// <summary>The trusted-peer certificates.</summary>
    public ObservableCollection<CertificateRowViewModel> Trusted { get; } = [];

    /// <summary>The rejected certificates, each of which can be promoted to trusted.</summary>
    public ObservableCollection<CertificateRowViewModel> Rejected { get; } = [];

    /// <summary>Lets an operator re-load the lists while the window is left open non-modally
    /// (design spec §2.2) — e.g. to see a freshly-rejected certificate show up after retrying a
    /// connection from the panel, without closing and reopening this window.</summary>
    public AsyncRelayCommand RefreshCommand { get; }

    /// <summary>The error currently on show, or null when there is none.</summary>
    public string? ErrorText
    {
        get => _errorText;
        private set => SetField(ref _errorText, value);
    }

    private async Task RefreshAsync()
    {
        try
        {
            var trusted = await _store.ListTrustedAsync(CancellationToken.None);
            var rejected = await _store.ListRejectedAsync(CancellationToken.None);

            Trusted.Clear();
            foreach (var certificate in trusted)
            {
                var thumbprint = certificate.Thumbprint;
                Trusted.Add(new CertificateRowViewModel(certificate,
                    new AsyncRelayCommand(() => DeleteTrustedAsync(thumbprint), onError: ex => ErrorText = ex.Message)));
            }

            Rejected.Clear();
            foreach (var certificate in rejected)
            {
                var thumbprint = certificate.Thumbprint;
                Rejected.Add(new CertificateRowViewModel(certificate,
                    new AsyncRelayCommand(() => DeleteRejectedAsync(thumbprint), onError: ex => ErrorText = ex.Message),
                    new AsyncRelayCommand(() => PromoteAsync(thumbprint), onError: ex => ErrorText = ex.Message)));
            }
        }
        catch (Exception ex)
        {
            ErrorText = ex.Message;
        }
    }

    private async Task DeleteTrustedAsync(string thumbprint)
    {
        ErrorText = null;
        if (!await _store.DeleteTrustedAsync(thumbprint, CancellationToken.None))
            ErrorText = "That certificate is no longer in the trusted store.";
        await RefreshAsync();
    }

    private async Task DeleteRejectedAsync(string thumbprint)
    {
        ErrorText = null;
        if (!await _store.DeleteRejectedAsync(thumbprint, CancellationToken.None))
            ErrorText = "That certificate is no longer in the rejected store.";
        await RefreshAsync();
    }

    private async Task PromoteAsync(string thumbprint)
    {
        ErrorText = null;
        if (!await _store.PromoteAsync(thumbprint, CancellationToken.None))
            ErrorText = "That certificate is no longer in the rejected store.";
        await RefreshAsync();
    }
}
