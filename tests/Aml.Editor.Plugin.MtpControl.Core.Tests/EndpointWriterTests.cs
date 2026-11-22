using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class EndpointWriterTests
{
    // DrillingModule.aml's one OPCUAServer element (Name="CPX_CEC"), verified directly against the
    // fixture file — see EndpointResolverTests for the same element via its resolved candidate.
    private const string DrillingModuleOpcUaServerElementId = "abf55672-7e22-4ab5-9fff-75cfc3b2694a";

    // Another element in DrillingModule.aml that exists but does NOT have an Endpoint attribute.
    private const string DrillingModuleElementWithoutEndpointId = "e323228a-8a12-4aef-ad0d-67cee587bbcd";

    [Fact]
    public async Task EditorDocumentEndpointWriter_updates_the_matching_elements_endpoint_attribute()
    {
        var document = FixtureLoader.DrillingModule();
        var writer = new EditorDocumentEndpointWriter();

        var result = await writer.WriteAsync(
            document, DrillingModuleOpcUaServerElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        Assert.Equal(EndpointWriteOutcome.Applied, result.Outcome);
        var candidates = EndpointResolver.Resolve(document, Mtp11Profile.Instance);
        Assert.Equal("opc.tcp://new-host:4840", Assert.Single(candidates).Url);
    }

    // TiaBohrmodul_Mtp20.aml's one OPCUAServer element (Name="Bohrmodul"), in the ServerAssemblies hierarchy.
    private const string Tia20OpcUaServerElementId = "778de043-9c83-4da0-a783-eac643e90012";

    /// <summary>
    /// The writers address the server element by ID, so they need no profile: the endpoint they write into a
    /// 2.0 document is the one <see cref="Mtp20Profile"/> resolves afterwards.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Both_writers_set_the_endpoint_of_a_2_0_server(bool containerWriter)
    {
        var document = FixtureLoader.Load("TiaBohrmodul_Mtp20.aml");
        IEndpointWriter writer = containerWriter ? new ContainerRepackEndpointWriter() : new EditorDocumentEndpointWriter();

        var before = Assert.Single(EndpointResolver.Resolve(document, Mtp20Profile.Instance));
        Assert.Equal(Tia20OpcUaServerElementId, before.ElementId);

        await writer.WriteAsync(document, before.ElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        var after = Assert.Single(EndpointResolver.Resolve(document, Mtp20Profile.Instance));
        Assert.Equal(Tia20OpcUaServerElementId, after.ElementId);
        Assert.Equal("opc.tcp://new-host:4840", after.Url);
    }

    [Fact]
    public async Task EditorDocumentEndpointWriter_throws_for_an_unknown_element_id()
    {
        var document = FixtureLoader.DrillingModule();
        var writer = new EditorDocumentEndpointWriter();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => writer.WriteAsync(document, "not-a-real-id", "opc.tcp://new-host:4840", CancellationToken.None));
    }

    [Fact]
    public async Task EditorDocumentEndpointWriter_throws_for_an_element_without_endpoint_attribute()
    {
        var document = FixtureLoader.DrillingModule();
        var writer = new EditorDocumentEndpointWriter();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => writer.WriteAsync(document, DrillingModuleElementWithoutEndpointId, "opc.tcp://new-host:4840", CancellationToken.None));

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
        var document = FixtureLoader.DrillingModule();
        var writer = new ContainerRepackEndpointWriter();

        var result = await writer.WriteAsync(
            document, DrillingModuleOpcUaServerElementId, "opc.tcp://new-host:4840", CancellationToken.None);

        Assert.Equal(EndpointWriteOutcome.AppliedContainerOutOfDate, result.Outcome);
        var candidates = EndpointResolver.Resolve(document, Mtp11Profile.Instance);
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
