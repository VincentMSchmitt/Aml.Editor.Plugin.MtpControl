using Aml.Editor.Plugin.MtpControl.Core.Credentials;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Credentials;

internal sealed class FakeCredentialStore : ICredentialStore
{
    private StoredCredential? _stored;

    internal void Seed(StoredCredential credential) => _stored = credential;

    public StoredCredential? Get() => _stored;

    public void Set(StoredCredential credential) => _stored = credential;

    public void Clear() => _stored = null;
}
