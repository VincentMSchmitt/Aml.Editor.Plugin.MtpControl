namespace Aml.Editor.Plugin.MtpControl.Core.Credentials;

/// <summary>A username/password pair held in an operating-system credential store.</summary>
/// <remarks>
/// Diverges from the MtpVerification copy: that one's identity property is <c>Email</c>, this
/// one's is <c>UserName</c>. Deliberate — PEA/OPC UA identity is by username, Semodia sign-in is by
/// email address; the two plugins authenticate against genuinely different things.
/// </remarks>
public sealed record StoredCredential(string UserName, string Password);
