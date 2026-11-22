using System.IO.Compression;
using Aml.Editor.Plugin.MtpControl.Core.Containers;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class ContainerRepackerTests
{
    private const string DrillingModuleOpcUaServerElementId = "abf55672-7e22-4ab5-9fff-75cfc3b2694a";

    private static string CopyFixtureToTempDirectory(string fixtureName)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"repack-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var destination = Path.Combine(directory, fixtureName);
        File.Copy(FixtureLoader.Path(fixtureName), destination);
        return destination;
    }

    private static Dictionary<string, byte[]> ReadEntries(string containerPath)
    {
        using var zip = ZipFile.OpenRead(containerPath);
        var result = new Dictionary<string, byte[]>();
        foreach (var entry in zip.Entries)
        {
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            result[entry.FullName] = buffer.ToArray();
        }
        return result;
    }

    [Fact]
    public async Task RepackAsync_replaces_the_manifest_and_leaves_every_other_entry_byte_identical()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var originalEntries = ReadEntries(containerPath);

            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var document = CAEXDocument.LoadFromFile(manifestPath);
            await new EditorDocumentEndpointWriter().WriteAsync(
                document, DrillingModuleOpcUaServerElementId, "opc.tcp://repacked-host:4840", CancellationToken.None);
            document.SaveToFile(manifestPath, true);

            var repacker = new ContainerRepacker();
            var result = await repacker.RepackAsync(
                containerPath, manifestPath, "opc.tcp://repacked-host:4840", CancellationToken.None);

            Assert.Equal("opc.tcp://repacked-host:4840", result.EndpointUrl);
            Assert.True(File.Exists(result.BackupPath));

            var repackedEntries = ReadEntries(containerPath);
            Assert.Equal(
                originalEntries.Keys.OrderBy(k => k, StringComparer.Ordinal),
                repackedEntries.Keys.OrderBy(k => k, StringComparer.Ordinal));
            foreach (var name in originalEntries.Keys.Where(n => !n.EndsWith(".aml", StringComparison.OrdinalIgnoreCase)))
                Assert.Equal(originalEntries[name], repackedEntries[name]);

            var reopenedManifest = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var reopenedDocument = CAEXDocument.LoadFromFile(reopenedManifest);
            var candidates = EndpointResolver.Resolve(reopenedDocument, Mtp11Profile.Instance);
            Assert.Equal("opc.tcp://repacked-host:4840", Assert.Single(candidates).Url);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    /// The TIA Portal containers — one MTP 1.1, one MTP 2.0 — name their manifest in lower case
    /// (<c>manifest.aml</c>, where the CODESYS fixtures use <c>Manifest.aml</c>). Write the endpoint, repack,
    /// and read the container back through the same path the plugin uses: the entry keeps its exact name,
    /// every other entry is byte-identical, and the reopened manifest extracts in full at the new endpoint.
    /// </summary>
    [Theory]
    [InlineData("TiaBohrmodul_Mtp11.mtp", MtpVersion.Mtp11)]
    [InlineData("TiaBohrmodul_Mtp20.mtp", MtpVersion.Mtp20)]
    public async Task RepackAsync_round_trips_a_TIA_container_of_either_version(string fixture, MtpVersion version)
    {
        const string newEndpoint = "opc.tcp://repacked-host:4840";

        var containerPath = CopyFixtureToTempDirectory(fixture);
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var originalEntries = ReadEntries(containerPath);
            Assert.Contains("manifest.aml", originalEntries.Keys);

            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var document = CAEXDocument.LoadFromFile(manifestPath);
            var server = Assert.Single(EndpointResolver.Resolve(document, MtpLoader.ProfileFor(version)));
            await new ContainerRepackEndpointWriter().WriteAsync(document, server.ElementId, newEndpoint, CancellationToken.None);
            document.SaveToFile(manifestPath, true);

            var result = await new ContainerRepacker().RepackAsync(containerPath, manifestPath, newEndpoint, CancellationToken.None);

            Assert.Equal(newEndpoint, result.EndpointUrl);
            Assert.True(File.Exists(result.BackupPath));

            var repackedEntries = ReadEntries(containerPath);
            Assert.Equal(
                originalEntries.Keys.OrderBy(k => k, StringComparer.Ordinal),
                repackedEntries.Keys.OrderBy(k => k, StringComparer.Ordinal));
            foreach (var name in originalEntries.Keys.Where(n => n != "manifest.aml"))
                Assert.Equal(originalEntries[name], repackedEntries[name]);

            var reader = new MtpContainerReader();
            Assert.False(string.IsNullOrWhiteSpace(reader.Read(containerPath).ModuleName));

            var loaded = MtpLoader.Load(CAEXDocument.LoadFromFile(reader.ExtractEmbeddedAml(containerPath)));
            Assert.Equal(version, loaded.Version.InUse);
            Assert.True(loaded.Extraction.IsOk, loaded.Extraction.Error);

            var model = loaded.Extraction.Value!;
            Assert.Equal(newEndpoint, Assert.Single(model.EndpointCandidates).Url);
            Assert.Equal(42, Assert.Single(model.Services).Nodes.Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Verifying through the 2.0 profile must still be a gate, not a pass-through.</summary>
    [Fact]
    public async Task RepackAsync_refuses_a_2_0_container_whose_manifest_lacks_the_expected_endpoint()
    {
        var containerPath = CopyFixtureToTempDirectory("TiaBohrmodul_Mtp20.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var originalBytes = File.ReadAllBytes(containerPath);
            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);

            await Assert.ThrowsAsync<RepackException>(() => new ContainerRepacker().RepackAsync(
                containerPath, manifestPath, "opc.tcp://does-not-match:4840", CancellationToken.None));

            Assert.Equal(originalBytes, File.ReadAllBytes(containerPath));
            Assert.False(File.Exists(containerPath + ".bak"));
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RepackAsync_refuses_a_container_with_an_unrecognized_entry()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            using (var zip = ZipFile.Open(containerPath, ZipArchiveMode.Update))
            {
                var extra = zip.CreateEntry("signature.p7s");
                using var stream = extra.Open();
                using var writer = new StreamWriter(stream);
                writer.Write("not a real signature");
            }

            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var repacker = new ContainerRepacker();

            var ex = await Assert.ThrowsAsync<RepackException>(() => repacker.RepackAsync(
                containerPath, manifestPath, "opc.tcp://localhost:4840", CancellationToken.None));
            Assert.Contains("signature.p7s", ex.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RepackAsync_refuses_and_leaves_no_temp_file_when_verification_fails()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            // The saved manifest still declares the fixture's real endpoint, not this one — the
            // post-build verification must catch the mismatch.
            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var repacker = new ContainerRepacker();

            await Assert.ThrowsAsync<RepackException>(() => repacker.RepackAsync(
                containerPath, manifestPath, "opc.tcp://does-not-match:4840", CancellationToken.None));

            Assert.Equal([containerPath], Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RepackAsync_leaves_no_temp_file_when_the_saved_manifest_cannot_be_read()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var missingManifestPath = Path.Combine(directory, "does-not-exist.aml");
            var repacker = new ContainerRepacker();

            await Assert.ThrowsAnyAsync<Exception>(() => repacker.RepackAsync(
                containerPath, missingManifestPath, "opc.tcp://localhost:4840", CancellationToken.None));

            Assert.Equal([containerPath], Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RepackAsync_with_no_expected_endpoint_publishes_the_saved_manifest()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var document = CAEXDocument.LoadFromFile(manifestPath);
            await new EditorDocumentEndpointWriter().WriteAsync(
                document, DrillingModuleOpcUaServerElementId, "opc.tcp://unverified-host:4840", CancellationToken.None);
            document.SaveToFile(manifestPath, true);

            var result = await new ContainerRepacker().RepackAsync(
                containerPath, manifestPath, expectedEndpointUrl: null, CancellationToken.None);

            Assert.Null(result.EndpointUrl);
            Assert.True(File.Exists(result.BackupPath));

            // The edit really did reach the container even though nothing asserted the URL.
            var reopened = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var candidates = EndpointResolver.Resolve(CAEXDocument.LoadFromFile(reopened), Mtp11Profile.Instance);
            Assert.Equal("opc.tcp://unverified-host:4840", Assert.Single(candidates).Url);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RepackAsync_with_no_expected_endpoint_still_refuses_a_manifest_that_is_not_CAEX()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var originalBytes = File.ReadAllBytes(containerPath);

            var manifestPath = Path.Combine(directory, "not-really-aml.aml");
            File.WriteAllText(manifestPath, "this is not CAEX at all");

            await Assert.ThrowsAsync<RepackException>(() => new ContainerRepacker().RepackAsync(
                containerPath, manifestPath, expectedEndpointUrl: null, CancellationToken.None));

            // The structural check is a real gate: the original is untouched and no temp survives.
            Assert.Equal(originalBytes, File.ReadAllBytes(containerPath));
            Assert.False(File.Exists(containerPath + ".bak"));
            Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
