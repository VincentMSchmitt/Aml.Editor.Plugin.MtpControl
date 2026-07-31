namespace Aml.Editor.Plugin.MtpControl.Core.Settings;

/// <summary>Which <see cref="Connection.PeaUserIdentity"/> case to build. A separate enum because
/// <see cref="Connection.PeaUserIdentity"/> itself is not JSON-settings material — its UserName case
/// carries a password (Windows Credential Manager only, never settings.json) and its Certificate
/// case carries a live X509Certificate2.</summary>
public enum IdentityKind { Anonymous, UserName, Certificate }
