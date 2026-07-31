using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using Opc.Ua;
using Aml.Editor.Plugin.MtpControl.Core.Connection;

namespace Aml.Editor.Plugin.MtpControl.Core.Trust;

/// <summary>
/// Reads and manages the same on-disk directory stores <see cref="PeaConnection"/> already
/// configures for the trusted-peer and rejected certificate lists (parent spec §4.2) — via the
/// OPC UA SDK's own <see cref="ICertificateStore"/>, never by reading files directly, so this can
/// never drift from what the SDK actually wrote.
/// </summary>
public sealed class CertificateTrustStore(PkiPaths pki)
{
    public Task<IReadOnlyList<CertificateInfo>> ListTrustedAsync(CancellationToken ct) =>
        ListAsync(pki.TrustedPeer, ct);

    public Task<IReadOnlyList<CertificateInfo>> ListRejectedAsync(CancellationToken ct) =>
        ListAsync(pki.Rejected, ct);

    /// <summary>Moves a certificate from the rejected store to the trusted-peer store. Returns
    /// <c>false</c>, touching neither store, if no rejected certificate has this thumbprint.</summary>
    public async Task<bool> PromoteAsync(string thumbprint, CancellationToken ct)
    {
        var rejectedStore = OpenStore(pki.Rejected);
        try
        {
            var certificates = await rejectedStore.EnumerateAsync(ct);
            var certificate = Find(certificates, thumbprint);
            if (certificate is null) return false;

            var trustedStore = OpenStore(pki.TrustedPeer);
            try
            {
                var alreadyTrusted = Find(await trustedStore.EnumerateAsync(ct), certificate.Thumbprint) is not null;
                if (!alreadyTrusted)
                {
                    await trustedStore.AddAsync(certificate, null, ct);
                }
            }
            finally
            {
                trustedStore.Close();
            }

            // Expected to succeed — certificate was just enumerated from this same store above —
            // but PromoteAsync's own result doesn't hinge on it: whether this call added the
            // certificate to the trusted store or found it already there, the certificate is
            // trusted by the time this returns, so promotion is reported successful either way.
            var removedFromRejected = await rejectedStore.DeleteAsync(certificate.Thumbprint, ct);
            Debug.Assert(removedFromRejected, "certificate was just found in the rejected store; deleting it by the same thumbprint should not fail");
            return true;
        }
        finally
        {
            rejectedStore.Close();
        }
    }

    public Task<bool> DeleteTrustedAsync(string thumbprint, CancellationToken ct) =>
        DeleteAsync(pki.TrustedPeer, thumbprint, ct);

    public Task<bool> DeleteRejectedAsync(string thumbprint, CancellationToken ct) =>
        DeleteAsync(pki.Rejected, thumbprint, ct);

    public async Task<CertificateInfo?> GetOwnCertificateAsync(CancellationToken ct)
    {
        var store = OpenStore(pki.Own);
        try
        {
            var certificates = await store.EnumerateAsync(ct);
            return certificates.Cast<X509Certificate2>().Select(ToInfo).FirstOrDefault();
        }
        finally
        {
            store.Close();
        }
    }

    /// <summary>Only deletes — <c>PeaConnection.EnsureClientCertificateAsync</c>'s existing
    /// <c>ApplicationInstance.CheckApplicationInstanceCertificatesAsync</c> call already creates a
    /// new certificate when none exists, so regeneration is naturally lazy, on the next connection
    /// attempt (design spec §2.3).</summary>
    public async Task RegenerateOwnCertificateAsync(CancellationToken ct)
    {
        var store = OpenStore(pki.Own);
        try
        {
            foreach (var certificate in await store.EnumerateAsync(ct))
                await store.DeleteAsync(certificate.Thumbprint, ct);
        }
        finally
        {
            store.Close();
        }
    }

    private static async Task<IReadOnlyList<CertificateInfo>> ListAsync(string storePath, CancellationToken ct)
    {
        var store = OpenStore(storePath);
        try
        {
            var certificates = await store.EnumerateAsync(ct);
            return certificates.Cast<X509Certificate2>().Select(ToInfo).ToList();
        }
        finally
        {
            store.Close();
        }
    }

    private static async Task<bool> DeleteAsync(string storePath, string thumbprint, CancellationToken ct)
    {
        var store = OpenStore(storePath);
        try
        {
            return await store.DeleteAsync(thumbprint, ct);
        }
        finally
        {
            store.Close();
        }
    }

    private static ICertificateStore OpenStore(string storePath) =>
        new CertificateTrustList { StoreType = CertificateStoreType.Directory, StorePath = storePath }.OpenStore();

    private static X509Certificate2? Find(X509Certificate2Collection certificates, string thumbprint) =>
        certificates.Cast<X509Certificate2>()
            .FirstOrDefault(c => string.Equals(c.Thumbprint, thumbprint, StringComparison.OrdinalIgnoreCase));

    private static CertificateInfo ToInfo(X509Certificate2 certificate) => new(
        certificate.Subject, certificate.Issuer, certificate.Thumbprint,
        certificate.NotBefore, certificate.NotAfter);
}
