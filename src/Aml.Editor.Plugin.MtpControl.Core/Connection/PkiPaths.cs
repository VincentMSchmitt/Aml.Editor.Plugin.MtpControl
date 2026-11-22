namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// The four certificate stores, under %APPDATA%\Aml.Editor.Plugin.MtpControl\pki (parent §4.1).
/// </summary>
public sealed record PkiPaths(string Own, string TrustedPeer, string TrustedIssuer, string Rejected)
{
    /// <summary>The standard per-user store layout under roaming application data.</summary>
    public static PkiPaths Default
    {
        get
        {
            var root = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Aml.Editor.Plugin.MtpControl", "pki");

            return new PkiPaths(
                Path.Combine(root, "own"),
                Path.Combine(root, "trusted"),
                Path.Combine(root, "issuer"),
                Path.Combine(root, "rejected"));
        }
    }
}
