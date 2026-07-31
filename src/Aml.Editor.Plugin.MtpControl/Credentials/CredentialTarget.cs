namespace Aml.Editor.Plugin.MtpControl.Credentials;

/// <summary>The one place that derives a Windows Credential Manager target name from an endpoint
/// URL — both the writer (Settings window's Identity tab) and the reader (PeaController's connect
/// path) must use this, or they silently diverge (this is exactly the bug this type fixes).</summary>
public static class CredentialTarget
{
    public static string For(string endpointUrl) => $"Aml.Editor.Plugin.MtpControl:{new Uri(endpointUrl).Host}";
}
