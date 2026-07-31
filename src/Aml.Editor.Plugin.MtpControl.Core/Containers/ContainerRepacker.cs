using System.IO.Compression;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Containers;

public sealed class ContainerRepacker : IContainerRepacker
{
    public Task<RepackResult> RepackAsync(
        string containerPath, string savedManifestPath, string expectedEndpointUrl, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var manifestEntryName = FindManifestEntryName(containerPath);
        RefuseUnrecognizedEntries(containerPath, manifestEntryName);

        var directory = Path.GetDirectoryName(containerPath)!;
        var tempPath = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");

        try
        {
            BuildRepackedArchive(containerPath, manifestEntryName, savedManifestPath, tempPath);
            VerifyEndpoint(tempPath, manifestEntryName, expectedEndpointUrl);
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

    private static void VerifyEndpoint(string tempPath, string manifestEntryName, string expectedEndpointUrl)
    {
        using var zip = ZipFile.OpenRead(tempPath);
        var entry = zip.GetEntry(manifestEntryName)
            ?? throw new RepackException("The repacked container lost its manifest entry.");

        using var entryStream = entry.Open();
        using var buffer = new MemoryStream();
        entryStream.CopyTo(buffer);
        buffer.Position = 0;
        var document = CAEXDocument.LoadFromStream(buffer);

        var candidates = EndpointResolver.Resolve(document);
        if (!candidates.Any(c => c.Url == expectedEndpointUrl))
            throw new RepackException(
                $"The repacked container's manifest does not declare the expected endpoint '{expectedEndpointUrl}'.");
    }
}
