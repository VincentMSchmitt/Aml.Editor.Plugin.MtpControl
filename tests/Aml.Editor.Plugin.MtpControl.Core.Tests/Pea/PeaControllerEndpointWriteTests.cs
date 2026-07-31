using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Containers;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerEndpointWriteTests
{
    private const string BohrmodulOpcUaServerElementId = "abf55672-7e22-4ab5-9fff-75cfc3b2694a";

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
    public void LoadDocument_with_an_EditorDocument_source_records_it_and_leaves_out_of_date_false()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Bohrmodul(), new MtpSource.EditorDocument("C:\\doc.aml"));

        Assert.Equal(new MtpSource.EditorDocument("C:\\doc.aml"), controller.Source);
        Assert.False(controller.IsContainerOutOfDate);
    }

    [Fact]
    public void LoadDocument_with_no_source_argument_leaves_Source_null()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Bohrmodul());

        Assert.Null(controller.Source);
    }

    [Fact]
    public void UnloadDocument_clears_Source_and_out_of_date()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Bohrmodul(), new MtpSource.Container("C:\\doc.mtp"));

        controller.UnloadDocument();

        Assert.Null(controller.Source);
        Assert.False(controller.IsContainerOutOfDate);
    }

    [Fact]
    public async Task WriteEndpointToDocumentAsync_against_an_EditorDocument_source_applies_and_refreshes_the_model()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Bohrmodul(), new MtpSource.EditorDocument("C:\\doc.aml"));

        var result = await controller.WriteEndpointToDocumentAsync(
            BohrmodulOpcUaServerElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        Assert.Equal(EndpointWriteOutcome.Applied, result.Outcome);
        Assert.False(controller.IsContainerOutOfDate);
        Assert.Equal("opc.tcp://new-host:4840", Assert.Single(controller.EndpointCandidates).Url);
    }

    [Fact]
    public async Task WriteEndpointToDocumentAsync_against_a_Container_source_marks_it_out_of_date()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Bohrmodul(), new MtpSource.Container("C:\\doc.mtp"));

        var result = await controller.WriteEndpointToDocumentAsync(
            BohrmodulOpcUaServerElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        Assert.Equal(EndpointWriteOutcome.AppliedContainerOutOfDate, result.Outcome);
        Assert.True(controller.IsContainerOutOfDate);
        Assert.Equal("opc.tcp://new-host:4840", Assert.Single(controller.EndpointCandidates).Url);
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
        controller.LoadDocument(FixtureLoader.Bohrmodul(), new MtpSource.EditorDocument("C:\\doc.aml"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.RepackContainerAsync("C:\\doc.aml", CancellationToken.None));
    }

    [Fact]
    public async Task RepackContainerAsync_throws_when_no_endpoint_has_been_applied_yet()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Bohrmodul(), new MtpSource.Container("C:\\doc.mtp"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            controller.RepackContainerAsync("C:\\doc.aml", CancellationToken.None));
    }

    [Fact]
    public async Task RepackContainerAsync_clears_IsContainerOutOfDate_after_a_successful_repack()
    {
        var containerPath = CopyFixtureToTempDirectory("Bohrmodul_new.mtp");
        var directory = Path.GetDirectoryName(containerPath)!;
        try
        {
            var manifestPath = new MtpContainerReader().ExtractEmbeddedAml(containerPath);
            var document = CAEXDocument.LoadFromFile(manifestPath);

            var controller = NewController();
            controller.LoadDocument(document, new MtpSource.Container(containerPath));

            await controller.WriteEndpointToDocumentAsync(
                BohrmodulOpcUaServerElementId, "opc.tcp://repacked-host:4840", CancellationToken.None);
            Assert.True(controller.IsContainerOutOfDate);

            document.SaveToFile(manifestPath, true);

            await controller.RepackContainerAsync(manifestPath, CancellationToken.None);

            Assert.False(controller.IsContainerOutOfDate);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
