using Aml.Editor.Plugin.MtpControl.Core.Containers;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerEndpointWriteTests
{
    private const string DrillingModuleOpcUaServerElementId = "abf55672-7e22-4ab5-9fff-75cfc3b2694a";

    private static PeaController NewController() => new();

    private static string CopyFixtureToTempDirectory(string fixtureName)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"pea-controller-repack-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var destination = Path.Combine(directory, fixtureName);
        File.Copy(FixtureLoader.Path(fixtureName), destination);
        return destination;
    }

    [Fact]
    public void LoadDocument_with_an_EditorDocument_source_records_it()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.DrillingModule(), new MtpSource.EditorDocument("C:\\doc.aml"));

        Assert.Equal(new MtpSource.EditorDocument("C:\\doc.aml"), controller.Source);
    }

    [Fact]
    public void LoadDocument_with_no_source_argument_leaves_Source_null()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.DrillingModule());

        Assert.Null(controller.Source);
    }

    [Fact]
    public void UnloadDocument_clears_Source()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.DrillingModule(), new MtpSource.Container("C:\\doc.mtp"));

        controller.UnloadDocument();

        Assert.Null(controller.Source);
    }

    [Fact]
    public async Task WriteEndpointToDocumentAsync_against_an_EditorDocument_source_applies_and_refreshes_the_model()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.DrillingModule(), new MtpSource.EditorDocument("C:\\doc.aml"));

        var result = await controller.WriteEndpointToDocumentAsync(
            DrillingModuleOpcUaServerElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        Assert.Equal(EndpointWriteOutcome.Applied, result.Outcome);
        Assert.Equal("opc.tcp://new-host:4840", Assert.Single(controller.EndpointCandidates).Url);
    }

    [Fact]
    public async Task WriteEndpointToDocumentAsync_against_a_Container_source_reports_the_container_outcome()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.DrillingModule(), new MtpSource.Container("C:\\doc.mtp"));

        var result = await controller.WriteEndpointToDocumentAsync(
            DrillingModuleOpcUaServerElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        Assert.Equal(EndpointWriteOutcome.AppliedContainerOutOfDate, result.Outcome);
    }

    [Fact]
    public async Task WriteEndpointToDocumentAsync_without_a_loaded_document_throws()
    {
        var controller = NewController();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.WriteEndpointToDocumentAsync("any-id", "opc.tcp://x:4840", CancellationToken.None));
    }

    [Fact]
    public async Task RepackContainerAsync_throws_when_the_source_is_not_a_container()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.DrillingModule(), new MtpSource.EditorDocument("C:\\doc.aml"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.RepackContainerAsync("C:\\doc.mtp", "C:\\doc.aml", CancellationToken.None));
    }

    [Fact]
    public async Task RepackContainerAsync_publishes_a_save_that_followed_no_endpoint_write()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var document = CAEXDocument.LoadFromFile(manifestPath);

            var controller = NewController();
            controller.LoadDocument(document, new MtpSource.Container(containerPath));

            // No WriteEndpointToDocumentAsync call at all — this is the "user edited something else
            // in the editor and pressed Ctrl+S" case, which used to throw.
            document.SaveToFile(manifestPath, true);

            var result = await controller.RepackContainerAsync(containerPath, manifestPath, CancellationToken.None);

            Assert.Null(result.EndpointUrl);
            Assert.True(File.Exists(result.BackupPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RepackContainerAsync_publishes_an_applied_endpoint()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var document = CAEXDocument.LoadFromFile(manifestPath);

            var controller = NewController();
            controller.LoadDocument(document, new MtpSource.Container(containerPath));

            await controller.WriteEndpointToDocumentAsync(
                DrillingModuleOpcUaServerElementId, "opc.tcp://repacked-host:4840", CancellationToken.None);

            document.SaveToFile(manifestPath, true);

            var result = await controller.RepackContainerAsync(containerPath, manifestPath, CancellationToken.None);

            Assert.Equal("opc.tcp://repacked-host:4840", result.EndpointUrl);
            Assert.True(File.Exists(result.BackupPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RepackContainerAsync_throws_and_touches_nothing_when_the_expected_container_path_does_not_match_the_loaded_source()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var document = CAEXDocument.LoadFromFile(manifestPath);

            var controller = NewController();
            controller.LoadDocument(document, new MtpSource.Container(containerPath));

            var containerBytesBefore = File.ReadAllBytes(containerPath);
            var manifestBytesBefore = File.ReadAllBytes(manifestPath);

            // The path a caller resolved for a *different* document — e.g. because a document swap
            // ran to completion while a repack confirmation dialog was on screen (Finding 1).
            var differentContainerPath = Path.Combine(directory, "some-other-container.mtp");

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                controller.RepackContainerAsync(differentContainerPath, manifestPath, CancellationToken.None));

            Assert.Equal(containerBytesBefore, File.ReadAllBytes(containerPath));
            Assert.Equal(manifestBytesBefore, File.ReadAllBytes(manifestPath));
            Assert.False(File.Exists(containerPath + ".bak"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task RepackContainerAsync_succeeds_on_a_second_save_after_the_endpoint_was_hand_edited_past_the_written_value()
    {
        var containerPath = CopyFixtureToTempDirectory("DrillingModule.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var document = CAEXDocument.LoadFromFile(manifestPath);

            var controller = NewController();
            controller.LoadDocument(document, new MtpSource.Container(containerPath));

            // First save: an endpoint write through the controller, then a repack — this leaves
            // _lastWrittenEndpointUrl set to X if the value is not cleared afterwards.
            await controller.WriteEndpointToDocumentAsync(
                DrillingModuleOpcUaServerElementId, "opc.tcp://first-write-host:4840", CancellationToken.None);
            document.SaveToFile(manifestPath, true);
            var firstResult = await controller.RepackContainerAsync(containerPath, manifestPath, CancellationToken.None);
            Assert.Equal("opc.tcp://first-write-host:4840", firstResult.EndpointUrl);

            // Second save: the endpoint is changed by hand in the document — i.e. NOT through
            // WriteEndpointToDocumentAsync — the way editing the editor's own tree would. The
            // controller never learns of this new value up front.
            var element = document.CAEXFile.InstanceHierarchy
                .SelectMany(h => h.Descendants<InternalElementType>())
                .First(e => e.ID == DrillingModuleOpcUaServerElementId);
            element.Attribute["Endpoint"]!.Value = "opc.tcp://hand-edited-host:4840";
            document.SaveToFile(manifestPath, true);

            // Regression: before the fix, the stale _lastWrittenEndpointUrl ("first-write-host")
            // was asserted against the manifest that now declares "hand-edited-host", and this
            // threw RepackException on every subsequent save until the document was reloaded.
            var secondResult = await controller.RepackContainerAsync(containerPath, manifestPath, CancellationToken.None);

            Assert.Null(secondResult.EndpointUrl);
            Assert.True(File.Exists(secondResult.BackupPath));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadDocument_clears_an_endpoint_override_from_the_previous_document()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.DrillingModule(), new MtpSource.EditorDocument("C:\\first.aml"));
        controller.EndpointUrlOverride = "opc.tcp://first-host:4840";

        controller.LoadDocument(FixtureLoader.DrillingModule(), new MtpSource.EditorDocument("C:\\second.aml"));

        Assert.Null(controller.EndpointUrlOverride);
    }

    [Fact]
    public void UnloadDocument_clears_an_endpoint_override()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.DrillingModule(), new MtpSource.EditorDocument("C:\\doc.aml"));
        controller.EndpointUrlOverride = "opc.tcp://some-host:4840";

        controller.UnloadDocument();

        Assert.Null(controller.EndpointUrlOverride);
    }
}
