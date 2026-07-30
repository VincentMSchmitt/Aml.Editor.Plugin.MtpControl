using System.Text;
using Xunit;
using Aml.Engine.CAEX;
using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Pea;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

public class PeaControllerLifecycleTests
{
    private static PeaController NewController() => new();

    /// <summary>Stempelmodul with its one real server's SUC path broken, so extraction still
    /// succeeds but EndpointCandidates comes back empty — see this plan's "Established facts".</summary>
    private static CAEXDocument StempelmodulWithNoServer()
    {
        var text = File.ReadAllText(FixtureLoader.Path("Stempelmodul.aml"));
        var mutated = text.Replace(
            "RefBaseSystemUnitPath=\"MTPCommunicationSUCLib/ServerAssembly/OPCUAServer\"",
            "RefBaseSystemUnitPath=\"MTPCommunicationSUCLib/ServerAssembly/OPCUAServer_Disabled\"");
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(mutated));
        return CAEXDocument.LoadFromStream(stream);
    }

    [Fact]
    public void Starts_Idle_with_no_document()
    {
        var controller = NewController();
        Assert.Equal(PeaControllerState.Idle, controller.State);
        Assert.Null(controller.Model);
        Assert.Empty(controller.EndpointCandidates);
    }

    [Fact]
    public void Loading_a_conformant_document_extracts_and_reports_Extracted()
    {
        var controller = NewController();
        var seen = new List<PeaControllerState>();
        controller.Changed += (_, _) => seen.Add(controller.State);

        controller.LoadDocument(FixtureLoader.Bohrmodul());

        Assert.Equal(PeaControllerState.Extracted, controller.State);
        Assert.NotNull(controller.Model);
        Assert.Equal(5, controller.Model!.Services.Count);
        Assert.Null(controller.ExtractionError);
        Assert.Equal([PeaControllerState.Extracted], seen);
    }

    [Fact]
    public void One_declared_server_is_auto_selectable()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Bohrmodul());

        var only = Assert.Single(controller.EndpointCandidates);
        Assert.Equal("opc.tcp://192.168.2.20:4840", only.Url);
    }

    [Fact]
    public void Multiple_declared_servers_all_come_back_as_candidates()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Load("MP_SeparatorType.aml"));

        Assert.Equal(2, controller.EndpointCandidates.Count);
        Assert.Contains(controller.EndpointCandidates, c => c.Url == "opc.tcp://172.16.1.100:48050");
        Assert.Contains(controller.EndpointCandidates, c => c.Url == "opc.tcp://127.0.0.1:48050");
    }

    [Fact]
    public void Zero_declared_servers_extracts_with_an_empty_candidate_list()
    {
        var controller = NewController();
        controller.LoadDocument(StempelmodulWithNoServer());

        Assert.Equal(PeaControllerState.Extracted, controller.State);
        Assert.NotNull(controller.Model);
        Assert.Single(controller.Model!.Services); // Stempelmodul's one service, untouched
        Assert.Empty(controller.EndpointCandidates);
    }

    [Fact]
    public void A_document_with_no_ModuleTypePackage_reports_the_extraction_error_and_stays_Idle()
    {
        var controller = NewController();
        var notAnMtp = CAEXDocument.New_CAEXDocument();

        controller.LoadDocument(notAnMtp);

        Assert.Equal(PeaControllerState.Idle, controller.State);
        Assert.Null(controller.Model);
        Assert.False(string.IsNullOrWhiteSpace(controller.ExtractionError));
    }

    [Fact]
    public void Loading_a_second_document_replaces_the_first()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Bohrmodul());
        controller.LoadDocument(FixtureLoader.Stempelmodul());

        Assert.Single(controller.Model!.Services);
    }

    [Fact]
    public void Unloading_returns_to_Idle()
    {
        var controller = NewController();
        controller.LoadDocument(FixtureLoader.Bohrmodul());

        controller.UnloadDocument();

        Assert.Equal(PeaControllerState.Idle, controller.State);
        Assert.Null(controller.Model);
        Assert.Empty(controller.EndpointCandidates);
    }
}
