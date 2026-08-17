namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

public interface IContainerRepacker
{
    /// <summary>
    /// Rebuilds <paramref name="containerPath"/> with <paramref name="savedManifestPath"/>'s bytes
    /// as its manifest entry, verifies the result, then atomically replaces the original
    /// (design spec §6.3 — build, verify, replace; never in place).
    /// </summary>
    /// <param name="expectedEndpointUrl">The URL the plugin wrote into the document, if it wrote
    /// one. Null verifies the repacked manifest structurally only — which is the ordinary case now
    /// that any save of the extracted AML can be published, not only an endpoint edit.</param>
    Task<RepackResult> RepackAsync(
        string containerPath, string savedManifestPath, string? expectedEndpointUrl, CancellationToken ct);
}

public sealed record RepackResult(string? EndpointUrl, string BackupPath);
