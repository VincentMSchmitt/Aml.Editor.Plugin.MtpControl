using Aml.Editor.Plugin.MtpControl.Core.Connection;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

/// <summary>
/// The certificate stores of every test that builds a real <see cref="PeaConnection"/>: a temp folder of this test
/// run, deleted when it ends. Never use <see cref="PkiPaths.Default"/> for that. It is the installed plugin's own
/// folder, so a test would leave certificates in it or delete the ones the user trusts.
/// </summary>
internal static class TestPki
{
    internal static PkiPaths Paths { get; } = Create();

    private static PkiPaths Create()
    {
        var root = Directory.CreateTempSubdirectory("MtpControlTestPki-").FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(root, recursive: true); } catch (IOException) { }
        };

        return new PkiPaths(
            Own: Path.Combine(root, "own"),
            TrustedPeer: Path.Combine(root, "trusted"),
            TrustedIssuer: Path.Combine(root, "issuer"),
            Rejected: Path.Combine(root, "rejected"));
    }
}
