namespace Aml.Editor.Plugin.MtpControl.Core.Credentials;

/// <summary>A username/password pair held in an operating-system credential store.</summary>
public sealed record StoredCredential(string UserName, string Password);
