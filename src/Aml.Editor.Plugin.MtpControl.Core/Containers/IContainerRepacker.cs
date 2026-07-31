namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

public interface IContainerRepacker
{
    /// <summary>
    /// Rebuilds <paramref name="containerPath"/> with <paramref name="savedManifestPath"/>'s bytes
    /// as its manifest entry, verifies the rebuilt container declares
    /// <paramref name="expectedEndpointUrl"/>, then atomically replaces the original
    /// (design spec §6.3 — build, verify, replace; never in place).
    /// </summary>
    Task<RepackResult> RepackAsync(
        string containerPath, string savedManifestPath, string expectedEndpointUrl, CancellationToken ct);
}

public sealed record RepackResult(string EndpointUrl, string BackupPath);
