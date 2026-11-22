using System.Security.Cryptography.X509Certificates;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// Who the client authenticates as. A closed hierarchy, so adding a kind is a compile error at
/// every switch rather than a silent fallthrough to anonymous.
/// </summary>
public abstract record PeaUserIdentity
{
    private PeaUserIdentity() { }

    /// <summary>The shared anonymous identity.</summary>
    public static PeaUserIdentity Anonymous { get; } = new AnonymousIdentity();

    /// <summary>Presents no user identity to the server.</summary>
    public sealed record AnonymousIdentity : PeaUserIdentity;

    /// <summary>
    /// The password is held only for the lifetime of the connect call. Persisting it belongs to
    /// Windows Credential Manager via <c>ICredentialStore</c>, never to settings.json (parent §5).
    /// </summary>
    /// <param name="User">The user name to authenticate as.</param>
    /// <param name="Password">The password, held only for the duration of the connect call.</param>
    public sealed record UserName(string User, string Password) : PeaUserIdentity;

    /// <summary>Authenticates with an X.509 certificate.</summary>
    /// <param name="Value">The certificate, including the private key needed to authenticate.</param>
    public sealed record Certificate(X509Certificate2 Value) : PeaUserIdentity;
}
