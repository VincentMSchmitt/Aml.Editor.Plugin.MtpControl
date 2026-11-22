using System.IO.Compression;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

/// <summary>
/// Rebuilds a container by building a new one, verifying it, then atomically replacing the
/// original — never editing in place, so a failure part-way leaves the original intact.
/// </summary>
public sealed class ContainerRepacker : IContainerRepacker
{
    /// <inheritdoc />
    public Task<RepackResult> RepackAsync(
        string containerPath, string savedManifestPath, string? expectedEndpointUrl, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var manifestEntryName = FindManifestEntryName(containerPath);
        RefuseUnrecognizedEntries(containerPath, manifestEntryName);

        var directory = Path.GetDirectoryName(containerPath)!;
        var tempPath = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");

        try
        {
            BuildRepackedArchive(containerPath, manifestEntryName, savedManifestPath, tempPath);
            VerifyRepack(tempPath, manifestEntryName, expectedEndpointUrl);
        }
        catch
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
            throw;
        }

        var backupPath = containerPath + ".bak";
        File.Replace(tempPath, containerPath, backupPath);

        return Task.FromResult(new RepackResult(expectedEndpointUrl, backupPath));
    }

    private static string FindManifestEntryName(string containerPath)
    {
        using var zip = ZipFile.OpenRead(containerPath);
        var manifest = zip.Entries
            .Where(e => e.FullName.EndsWith(".aml", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.Name.Contains("manifest", StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault();
        return manifest?.FullName
            ?? throw new RepackException("No manifest (.aml) entry found in the container.");
    }

    private static bool IsKnownAuxiliary(string entryName) =>
        entryName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)
        || entryName.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase)
        || entryName.EndsWith(".xsd", StringComparison.OrdinalIgnoreCase);

    private static void RefuseUnrecognizedEntries(string containerPath, string manifestEntryName)
    {
        using var zip = ZipFile.OpenRead(containerPath);
        foreach (var entry in zip.Entries)
        {
            if (entry.FullName == manifestEntryName) continue;
            if (!IsKnownAuxiliary(entry.FullName))
                throw new RepackException(
                    $"Unrecognized entry '{entry.FullName}' — refusing to repack a container with unknown parts.");
        }
    }

    private static void BuildRepackedArchive(
        string containerPath, string manifestEntryName, string savedManifestPath, string tempPath)
    {
        using var source = ZipFile.OpenRead(containerPath);
        using var destination = ZipFile.Open(tempPath, ZipArchiveMode.Create);

        foreach (var entry in source.Entries)
        {
            var newEntry = destination.CreateEntry(entry.FullName);
            using var newEntryStream = newEntry.Open();

            if (entry.FullName == manifestEntryName)
            {
                using var manifestStream = File.OpenRead(savedManifestPath);
                manifestStream.CopyTo(newEntryStream);
            }
            else
            {
                using var sourceStream = entry.Open();
                sourceStream.CopyTo(newEntryStream);
            }
        }
    }

    /// <summary>
    /// The profile that knows where this manifest's servers are: the one for the version the file itself is,
    /// not one the user may have forced for reading, because the endpoint was written into the file's own server
    /// element. When the file's version cannot be determined, both are tried — the check is only that the
    /// expected endpoint is declared by some server, which neither profile can find in the other's structure.
    /// </summary>
    private static IEnumerable<MtpProfile> VerificationProfiles(CAEXDocument document) =>
        MtpVersionDetector.Detect(document).FileVersion is { } version
            ? [MtpLoader.ProfileFor(version)]
            : [Mtp11Profile.Instance, Mtp20Profile.Instance];

    /// <summary>The gate between building the temp archive and replacing the original. The manifest
    /// must always parse; the endpoint is asserted only when the caller wrote one.</summary>
    private static void VerifyRepack(string tempPath, string manifestEntryName, string? expectedEndpointUrl)
    {
        using var zip = ZipFile.OpenRead(tempPath);
        var entry = zip.GetEntry(manifestEntryName)
            ?? throw new RepackException("The repacked container lost its manifest entry.");

        CAEXDocument? document;
        using (var entryStream = entry.Open())
        using (var buffer = new MemoryStream())
        {
            entryStream.CopyTo(buffer);
            buffer.Position = 0;
            try
            {
                document = CAEXDocument.LoadFromStream(buffer);
            }
            catch (Exception ex)
            {
                throw new RepackException(
                    $"The repacked container's manifest is not a valid CAEX document: {ex.Message}");
            }
        }

        if (document is null)
            throw new RepackException("The repacked container's manifest is not a valid CAEX document.");

        if (expectedEndpointUrl is null) return;

        var candidates = VerificationProfiles(document).SelectMany(p => EndpointResolver.Resolve(document, p));
        if (!candidates.Any(c => c.Url == expectedEndpointUrl))
            throw new RepackException(
                $"The repacked container's manifest does not declare the expected endpoint '{expectedEndpointUrl}'.");
    }
}
