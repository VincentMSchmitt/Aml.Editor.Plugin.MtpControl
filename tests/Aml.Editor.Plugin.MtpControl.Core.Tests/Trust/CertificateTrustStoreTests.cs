using System.Security.Cryptography.X509Certificates;
using Opc.Ua;
using Opc.Ua.Security.Certificates;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Trust;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Trust;

public sealed class CertificateTrustStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("MtpControlTrustStoreTests-").FullName;
    private readonly PkiPaths _pki;
    private readonly CertificateTrustStore _store;

    public CertificateTrustStoreTests()
    {
        _pki = new PkiPaths(
            Own: Path.Combine(_root, "own"),
            TrustedPeer: Path.Combine(_root, "trusted"),
            TrustedIssuer: Path.Combine(_root, "issuer"),
            Rejected: Path.Combine(_root, "rejected"));
        _store = new CertificateTrustStore(_pki);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static X509Certificate2 NewSelfSignedCertificate(string subject) =>
        CertificateBuilder.Create($"CN={subject}").CreateForRSA();

    private static async Task SeedAsync(string storePath, X509Certificate2 certificate)
    {
        var store = new CertificateTrustList { StoreType = CertificateStoreType.Directory, StorePath = storePath }.OpenStore();
        try
        {
            await store.AddAsync(certificate, null, CancellationToken.None);
        }
        finally
        {
            store.Close();
        }
    }

    [Fact]
    public async Task Listing_trusted_returns_a_seeded_certificate()
    {
        var certificate = NewSelfSignedCertificate("trusted-one");
        await SeedAsync(_pki.TrustedPeer, certificate);

        var trusted = await _store.ListTrustedAsync(CancellationToken.None);

        Assert.Contains(trusted, c => c.Thumbprint == certificate.Thumbprint);
    }

    [Fact]
    public async Task Listing_rejected_returns_a_seeded_certificate()
    {
        var certificate = NewSelfSignedCertificate("rejected-one");
        await SeedAsync(_pki.Rejected, certificate);

        var rejected = await _store.ListRejectedAsync(CancellationToken.None);

        Assert.Contains(rejected, c => c.Thumbprint == certificate.Thumbprint);
    }

    [Fact]
    public async Task Promoting_a_rejected_certificate_moves_it_to_trusted()
    {
        var certificate = NewSelfSignedCertificate("to-promote");
        await SeedAsync(_pki.Rejected, certificate);

        var promoted = await _store.PromoteAsync(certificate.Thumbprint, CancellationToken.None);

        Assert.True(promoted);
        Assert.Contains(await _store.ListTrustedAsync(CancellationToken.None), c => c.Thumbprint == certificate.Thumbprint);
        Assert.DoesNotContain(await _store.ListRejectedAsync(CancellationToken.None), c => c.Thumbprint == certificate.Thumbprint);
    }

    [Fact]
    public async Task Promoting_a_certificate_already_in_the_trusted_store_is_not_an_error()
    {
        var certificate = NewSelfSignedCertificate("already-trusted");
        await SeedAsync(_pki.TrustedPeer, certificate);
        await SeedAsync(_pki.Rejected, certificate);

        var promoted = await _store.PromoteAsync(certificate.Thumbprint, CancellationToken.None);

        Assert.True(promoted);
        var trusted = await _store.ListTrustedAsync(CancellationToken.None);
        Assert.Single(trusted, c => c.Thumbprint == certificate.Thumbprint);
        Assert.DoesNotContain(await _store.ListRejectedAsync(CancellationToken.None), c => c.Thumbprint == certificate.Thumbprint);
    }

    [Fact]
    public async Task Promoting_an_unknown_thumbprint_is_a_no_op()
    {
        var promoted = await _store.PromoteAsync("0000000000000000000000000000000000000000", CancellationToken.None);

        Assert.False(promoted);
        Assert.Empty(await _store.ListTrustedAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Deleting_a_trusted_certificate_removes_it()
    {
        var certificate = NewSelfSignedCertificate("to-delete-trusted");
        await SeedAsync(_pki.TrustedPeer, certificate);

        var deleted = await _store.DeleteTrustedAsync(certificate.Thumbprint, CancellationToken.None);

        Assert.True(deleted);
        Assert.Empty(await _store.ListTrustedAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Deleting_a_rejected_certificate_removes_it()
    {
        var certificate = NewSelfSignedCertificate("to-delete-rejected");
        await SeedAsync(_pki.Rejected, certificate);

        var deleted = await _store.DeleteRejectedAsync(certificate.Thumbprint, CancellationToken.None);

        Assert.True(deleted);
        Assert.Empty(await _store.ListRejectedAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Deleting_an_unknown_thumbprint_is_a_no_op()
    {
        var deleted = await _store.DeleteTrustedAsync("0000000000000000000000000000000000000000", CancellationToken.None);

        Assert.False(deleted);
    }

    [Fact]
    public async Task Getting_the_own_certificate_returns_the_seeded_one()
    {
        var certificate = NewSelfSignedCertificate("own-cert");
        await SeedAsync(_pki.Own, certificate);

        var own = await _store.GetOwnCertificateAsync(CancellationToken.None);

        Assert.NotNull(own);
        Assert.Equal(certificate.Thumbprint, own!.Thumbprint);
    }

    [Fact]
    public async Task Getting_the_own_certificate_returns_null_when_none_exists()
    {
        var own = await _store.GetOwnCertificateAsync(CancellationToken.None);

        Assert.Null(own);
    }

    [Fact]
    public async Task Regenerating_empties_the_own_store()
    {
        var certificate = NewSelfSignedCertificate("to-regenerate");
        await SeedAsync(_pki.Own, certificate);

        await _store.RegenerateOwnCertificateAsync(CancellationToken.None);

        Assert.Null(await _store.GetOwnCertificateAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Regenerating_an_already_empty_store_is_a_no_op()
    {
        await _store.RegenerateOwnCertificateAsync(CancellationToken.None); // must not throw

        Assert.Null(await _store.GetOwnCertificateAsync(CancellationToken.None));
    }
}
