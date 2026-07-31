using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class EndpointWriterTests
{
    // Bohrmodul_new.aml's one OPCUAServer element (Name="CPX_CEC"), verified directly against the
    // fixture file — see EndpointResolverTests for the same element via its resolved candidate.
    private const string BohrmodulOpcUaServerElementId = "abf55672-7e22-4ab5-9fff-75cfc3b2694a";

    // Another element in Bohrmodul_new.aml that exists but does NOT have an Endpoint attribute.
    private const string BohrmodulElementWithoutEndpointId = "e323228a-8a12-4aef-ad0d-67cee587bbcd";

    [Fact]
    public async Task EditorDocumentEndpointWriter_updates_the_matching_elements_endpoint_attribute()
    {
        var document = FixtureLoader.Bohrmodul();
        var writer = new EditorDocumentEndpointWriter();

        var result = await writer.WriteAsync(
            document, BohrmodulOpcUaServerElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        Assert.Equal(EndpointWriteOutcome.Applied, result.Outcome);
        var candidates = EndpointResolver.Resolve(document);
        Assert.Equal("opc.tcp://new-host:4840", Assert.Single(candidates).Url);
    }

    [Fact]
    public async Task EditorDocumentEndpointWriter_throws_for_an_unknown_element_id()
    {
        var document = FixtureLoader.Bohrmodul();
        var writer = new EditorDocumentEndpointWriter();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => writer.WriteAsync(document, "not-a-real-id", "opc.tcp://new-host:4840", CancellationToken.None));
    }

    [Fact]
    public async Task EditorDocumentEndpointWriter_throws_for_an_element_without_endpoint_attribute()
    {
        var document = FixtureLoader.Bohrmodul();
        var writer = new EditorDocumentEndpointWriter();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => writer.WriteAsync(document, BohrmodulElementWithoutEndpointId, "opc.tcp://new-host:4840", CancellationToken.None));

        Assert.Contains("Endpoint", ex.Message);
    }

    [Fact]
    public void EditorDocumentEndpointWriter_applies_only_to_EditorDocument_sources()
    {
        var writer = new EditorDocumentEndpointWriter();

        Assert.True(writer.AppliesTo(new MtpSource.EditorDocument("C:\\doc.aml")));
        Assert.False(writer.AppliesTo(new MtpSource.Container("C:\\doc.mtp")));
    }

    [Fact]
    public async Task ContainerRepackEndpointWriter_updates_the_document_and_reports_out_of_date()
    {
        var document = FixtureLoader.Bohrmodul();
        var writer = new ContainerRepackEndpointWriter();

        var result = await writer.WriteAsync(
            document, BohrmodulOpcUaServerElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        Assert.Equal(EndpointWriteOutcome.AppliedContainerOutOfDate, result.Outcome);
        var candidates = EndpointResolver.Resolve(document);
        Assert.Equal("opc.tcp://new-host:4840", Assert.Single(candidates).Url);
    }

    [Fact]
    public void ContainerRepackEndpointWriter_applies_only_to_Container_sources()
    {
        var writer = new ContainerRepackEndpointWriter();

        Assert.True(writer.AppliesTo(new MtpSource.Container("C:\\doc.mtp")));
        Assert.False(writer.AppliesTo(new MtpSource.EditorDocument("C:\\doc.aml")));
    }
}
