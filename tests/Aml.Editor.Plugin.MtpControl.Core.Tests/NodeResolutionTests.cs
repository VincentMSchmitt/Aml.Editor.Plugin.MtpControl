using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class NodeResolutionTests
{
    private static ServiceModel MoveX()
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);
        return result.Value!.Services.Single(s => s.ElementName == "MTP_GVL_MoveX_Axis");
    }

    [Fact]
    public void Every_variable_the_panel_binds_is_resolved()
    {
        var nodes = MoveX().Nodes;

        foreach (var name in new[]
                 {
                     "StateCur", "CommandEn", "CommandOp",
                     "ProcedureCur", "ProcedureReq", "ProcedureOp",
                     "StateChannel", "StateOffAct", "StateOpAct", "StateAutAct",
                     "StateOffOp", "StateOpOp", "StateAutOp",
                     "SrcChannel", "SrcIntAct", "SrcExtAct", "SrcIntOp", "SrcExtOp",
                     "WQC", "OSLevel"
                 })
        {
            Assert.True(nodes.ContainsKey(name), $"missing node for {name}");
        }
    }

    [Fact]
    public void A_resolved_node_carries_its_identifier_namespace_and_access()
    {
        var stateCur = MoveX().Nodes["StateCur"];

        const string expectedIdentifier =
            "|var|CODESYS Control Win V3.Bohrmodul.MTP_GVL.MoveX_Axis.StateCur";
        Assert.Equal(expectedIdentifier, stateCur.Identifier);
        Assert.Equal("4", stateCur.Namespace);   // DrillingModule bakes in a namespace INDEX
        Assert.True(stateCur.Access is 1 or 3);
    }

    [Fact]
    public void StampingModule_carries_a_namespace_URI_rather_than_an_index()
    {
        // The two real fixtures genuinely disagree on this, which is why NodeRef.Namespace is a
        // raw string resolved at connect time rather than an int parsed here.
        var result = MtpModelExtractor.Extract(FixtureLoader.StampingModule(), Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);

        var stateCur = result.Value!.Services.Single().Nodes["StateCur"];

        Assert.Equal("CODESYSSPV3/3S/IecVarAccess_Oliver", stateCur.Namespace);
        Assert.StartsWith("|var|CODESYS Control Win V3.", stateCur.Identifier);
    }

    [Fact]
    public void TagName_comes_from_the_service_instance_and_drives_the_display_name()
    {
        var moveX = MoveX();

        Assert.Equal("MoveDrill X", moveX.TagName);
        Assert.Equal("MoveDrill X", moveX.DisplayName);
    }

    [Fact]
    public void DisplayName_falls_back_to_the_element_name_when_TagName_is_blank()
    {
        var withoutTag = new ServiceModel(
            ElementName: "MTP_GVL_MoveX_Axis",
            ElementId: "irrelevant",
            RefId: "irrelevant",
            TagName: "   ",
            TagDescription: null,
            Procedures: [],
            Nodes: new Dictionary<string, NodeRef>());

        Assert.Equal("MTP_GVL_MoveX_Axis", withoutTag.DisplayName);
    }

    [Fact]
    public void Every_service_in_DrillingModule_resolves_its_state_and_command_nodes()
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);

        Assert.All(result.Value!.Services, service =>
        {
            Assert.True(service.Nodes.ContainsKey("StateCur"), $"{service.ElementName} has no StateCur");
            Assert.True(service.Nodes.ContainsKey("CommandOp"), $"{service.ElementName} has no CommandOp");
            Assert.True(service.Nodes.ContainsKey("CommandEn"), $"{service.ElementName} has no CommandEn");
        });
    }

    // FIX 1: both fixtures declare their Identifier attributes as OPCUAStringNodeIDType (verified
    // against the AttributeTypeLib in each fixture); NodeRef must carry that through as
    // NodeIdKind.String rather than discarding it. A numeric/GUID/opaque node ID would otherwise
    // be silently treated the same way, which is exactly the failure this fix prevents.
    [Fact]
    public void DrillingModule_nodes_carry_the_String_NodeId_kind()
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);

        Assert.NotEmpty(result.Value!.Services);
        Assert.All(result.Value.Services, service =>
        {
            Assert.NotEmpty(service.Nodes);
            Assert.All(service.Nodes.Values, node => Assert.Equal(NodeIdKind.String, node.Kind));
        });
    }

    [Fact]
    public void StampingModule_nodes_carry_the_String_NodeId_kind()
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.StampingModule(), Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);

        var service = Assert.Single(result.Value!.Services);
        Assert.NotEmpty(service.Nodes);
        Assert.All(service.Nodes.Values, node => Assert.Equal(NodeIdKind.String, node.Kind));
    }
}
