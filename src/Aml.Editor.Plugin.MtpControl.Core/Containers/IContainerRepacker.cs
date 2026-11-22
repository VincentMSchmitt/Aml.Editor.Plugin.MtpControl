namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

/// <summary>Rebuilds an MTP container around an edited manifest, without ever writing in place.</summary>
public interface IContainerRepacker
{
    /// <summary>
    /// Rebuilds <paramref name="containerPath"/> with <paramref name="savedManifestPath"/>'s bytes
    /// as its manifest entry, verifies the result, then atomically replaces the original
    /// (design spec §6.3 — build, verify, replace; never in place).
    /// </summary>
    /// <param name="containerPath">The container to rebuild.</param>
    /// <param name="savedManifestPath">The edited AML to use as the new manifest entry.</param>
    /// <param name="expectedEndpointUrl">The URL the plugin wrote into the document, if it wrote
    /// one. Null verifies the repacked manifest structurally only — which is the ordinary case now
    /// that any save of the extracted AML can be published, not only an endpoint edit.</param>
    /// <param name="ct">Cancels the repack. The original is untouched until the final replace.</param>
    /// <returns>The verified endpoint and where the original was backed up.</returns>
    /// <exception cref="RepackException">The container could not be safely rebuilt or verified.</exception>
    Task<RepackResult> RepackAsync(
        string containerPath, string savedManifestPath, string? expectedEndpointUrl, CancellationToken ct);
}

/// <summary>What a successful repack produced.</summary>
/// <param name="EndpointUrl">The endpoint found in the verified manifest, if one was checked for.</param>
/// <param name="BackupPath">Where the original container was preserved before being replaced.</param>
public sealed record RepackResult(string? EndpointUrl, string BackupPath);
