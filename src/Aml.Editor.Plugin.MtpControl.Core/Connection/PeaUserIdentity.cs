using System.Security.Cryptography.X509Certificates;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// Who the client authenticates as. A closed hierarchy, so adding a kind is a compile error at
/// every switch rather than a silent fallthrough to anonymous.
/// </summary>
public abstract record PeaUserIdentity
{
    private PeaUserIdentity() { }

    public static PeaUserIdentity Anonymous { get; } = new AnonymousIdentity();

    public sealed record AnonymousIdentity : PeaUserIdentity;

    /// <summary>
    /// The password is held only for the lifetime of the connect call. Persisting it belongs to
    /// Windows Credential Manager via <c>ICredentialStore</c>, never to settings.json (parent §5).
    /// </summary>
    public sealed record UserName(string User, string Password) : PeaUserIdentity;

    public sealed record Certificate(X509Certificate2 Value) : PeaUserIdentity;
}
