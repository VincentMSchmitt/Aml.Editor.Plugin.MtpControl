namespace Aml.Editor.Plugin.MtpControl.Core.Settings;

/// <summary>Which <see cref="Connection.PeaUserIdentity"/> case to build. A separate enum because
/// <see cref="Connection.PeaUserIdentity"/> itself is not JSON-settings material — its UserName case
/// carries a password (Windows Credential Manager only, never settings.json) and its Certificate
/// case carries a live X509Certificate2.</summary>
public enum IdentityKind
{
    /// <summary>Connect without presenting a user identity.</summary>
    Anonymous,

    /// <summary>Connect with a username and password from the Windows Credential Manager.</summary>
    UserName,

    /// <summary>Connect with an X.509 certificate from the Windows certificate store.</summary>
    Certificate
}
