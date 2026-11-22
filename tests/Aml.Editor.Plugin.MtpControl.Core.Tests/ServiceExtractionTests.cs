using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class ServiceExtractionTests
{
    private static PeaModel Extract(CAEXDocument document)
    {
        var result = MtpModelExtractor.Extract(document, Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);
        return result.Value!;
    }

    [Fact]
    public void DrillingModule_yields_its_five_services()
    {
        var model = Extract(FixtureLoader.DrillingModule());

        Assert.Equal(5, model.Services.Count);
        Assert.Equal(
            new[] { "MTP_GVL_Drill_1", "MTP_GVL_Drill_2", "MTP_GVL_MoveHL",
                    "MTP_GVL_MoveX_Axis", "MTP_GVL_MoveZ_Axis" },
            model.Services.Select(s => s.ElementName).OrderBy(n => n).ToArray());
    }

    [Fact]
    public void DrillingModule_yields_seven_procedures_across_those_services()
    {
        var model = Extract(FixtureLoader.DrillingModule());

        Assert.Equal(7, model.Services.Sum(s => s.Procedures.Count));
    }

    [Fact]
    public void Procedures_carry_their_id_and_self_completing_flag()
    {
        var model = Extract(FixtureLoader.DrillingModule());

        var moveX = model.Services.Single(s => s.ElementName == "MTP_GVL_MoveX_Axis");
        Assert.Equal(2, moveX.Procedures.Count);
        Assert.Equal(
            new int?[] { 1, 2 },
            moveX.Procedures.Select(p => p.ProcedureId).OrderBy(i => i).ToArray());
        Assert.All(moveX.Procedures, p => Assert.True(p.IsSelfCompleting));

        var drill = model.Services.Single(s => s.ElementName == "MTP_GVL_Drill_1");
        var stdDrill = Assert.Single(drill.Procedures);
        Assert.Equal("Std_Drill", stdDrill.Name);
        Assert.Equal((int?)1, stdDrill.ProcedureId);
        Assert.False(stdDrill.IsSelfCompleting);
    }

    [Fact]
    public void Services_carry_the_RefID_that_links_them_to_their_instance()
    {
        var model = Extract(FixtureLoader.DrillingModule());

        var moveX = model.Services.Single(s => s.ElementName == "MTP_GVL_MoveX_Axis");
        Assert.Equal("a26f44aa-bf00-4acb-9936-2a8ff54177f6", moveX.RefId);
        Assert.All(model.Services, s => Assert.False(string.IsNullOrWhiteSpace(s.RefId)));
    }

    [Fact]
    public void StampingModule_yields_its_single_service_and_procedure()
    {
        var model = Extract(FixtureLoader.StampingModule());

        var only = Assert.Single(model.Services);
        Assert.Single(only.Procedures);
    }

    [Fact]
    public void ModuleName_comes_from_the_ModuleTypePackage_element_name()
    {
        // The fixture's file was anglicised (DrillingModule.aml); its CAEX module identity is
        // unchanged from the original export, so the expected value here is still German.
        var model = Extract(FixtureLoader.DrillingModule());

        const string expectedModuleName = "Bohrmodul";
        Assert.Equal(expectedModuleName, model.ModuleName);
    }

    [Fact]
    public void The_endpoint_is_carried_on_the_model()
    {
        var model = Extract(FixtureLoader.DrillingModule());

        var endpoint = Assert.Single(model.EndpointCandidates);
        Assert.Equal("opc.tcp://localhost:4840", endpoint.Url);
    }

    [Fact]
    public void A_document_that_is_not_an_MTP_fails_by_value_rather_than_throwing()
    {
        var empty = CAEXDocument.New_CAEXDocument();

        var result = MtpModelExtractor.Extract(empty, Mtp11Profile.Instance);

        Assert.False(result.IsOk);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }
}
