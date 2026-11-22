using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Opc.Ua;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

public class NodeIdResolverTests
{
    /// <summary>Index 0 is always the OPC UA base namespace; 1..3 pad it out so index 4 is real.</summary>
    private static NamespaceTable Table() => new(
        ["http://opcfoundation.org/UA/", "urn:one", "urn:two", "urn:three", "CODESYSSPV3/3S/IecVarAccess"]);

    [Fact]
    public void A_namespace_uri_present_in_the_table_resolves_by_uri()
    {
        var node = new NodeRef("CODESYSSPV3/3S/IecVarAccess", "|var|X.Y", 1, NodeIdKind.String);

        var result = NodeIdResolver.Resolve(node, Table());

        Assert.Equal(NodeResolutionKind.ResolvedByUri, result.Kind);
        Assert.Equal(new NodeId("|var|X.Y", 4), result.NodeId);
        Assert.Null(result.Reason);
    }

    [Fact]
    public void A_bare_index_within_range_resolves_but_is_marked_unverified()
    {
        // DrillingModule.aml's real shape: the index is baked in at export time.
        var node = new NodeRef("4", "CODESYS Control Win V3.DrillingModule.MTP_GVL.Drill_1.StateCur",
            1, NodeIdKind.String);

        var result = NodeIdResolver.Resolve(node, Table());

        Assert.Equal(NodeResolutionKind.ResolvedByBakedIndex, result.Kind);
        Assert.Equal(4, result.NodeId!.NamespaceIndex);
    }

    [Fact]
    public void A_bare_index_beyond_the_table_is_unresolved()
    {
        var node = new NodeRef("99", "X", 1, NodeIdKind.String);

        var result = NodeIdResolver.Resolve(node, Table());

        Assert.Equal(NodeResolutionKind.Unresolved, result.Kind);
        Assert.Null(result.NodeId);
        Assert.Contains("99", result.Reason);
        Assert.Contains("5", result.Reason); // the table's size, so the mismatch is visible
    }

    [Fact]
    public void A_namespace_uri_absent_from_the_table_is_unresolved()
    {
        var node = new NodeRef("urn:not-on-this-server", "X", 1, NodeIdKind.String);

        var result = NodeIdResolver.Resolve(node, Table());

        Assert.Equal(NodeResolutionKind.Unresolved, result.Kind);
        Assert.Contains("urn:not-on-this-server", result.Reason);
    }

    [Fact]
    public void An_unknown_node_id_kind_is_never_guessed_as_string()
    {
        var node = new NodeRef("4", "looks-like-a-string", 1, NodeIdKind.Unknown);

        var result = NodeIdResolver.Resolve(node, Table());

        Assert.Equal(NodeResolutionKind.Unresolved, result.Kind);
        Assert.Contains("kind", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(NodeIdKind.Numeric, "42")]
    [InlineData(NodeIdKind.Guid, "8a1f5b3c-2d4e-4f60-9a7b-1c2d3e4f5a6b")]
    [InlineData(NodeIdKind.Opaque, "AQIDBA==")]
    public void Every_node_id_kind_builds_its_own_encoding(NodeIdKind kind, string identifier)
    {
        var result = NodeIdResolver.Resolve(new NodeRef("4", identifier, 1, kind), Table());

        Assert.Equal(NodeResolutionKind.ResolvedByBakedIndex, result.Kind);
        var expectedIdType = kind switch
        {
            NodeIdKind.Numeric => IdType.Numeric,
            NodeIdKind.Guid => IdType.Guid,
            NodeIdKind.Opaque => IdType.Opaque,
            _ => IdType.String
        };
        Assert.Equal(expectedIdType, result.NodeId!.IdType);
    }

    [Theory]
    [InlineData(NodeIdKind.Numeric, "not-a-number")]
    [InlineData(NodeIdKind.Guid, "not-a-guid")]
    [InlineData(NodeIdKind.Opaque, "not!base64!")]
    public void An_identifier_that_does_not_parse_for_its_kind_is_unresolved(
        NodeIdKind kind, string identifier)
    {
        var result = NodeIdResolver.Resolve(new NodeRef("4", identifier, 1, kind), Table());

        Assert.Equal(NodeResolutionKind.Unresolved, result.Kind);
    }

    [Fact]
    public void A_blank_namespace_or_identifier_is_unresolved()
    {
        Assert.Equal(NodeResolutionKind.Unresolved,
            NodeIdResolver.Resolve(new NodeRef("", "X", 1, NodeIdKind.String), Table()).Kind);
        Assert.Equal(NodeResolutionKind.Unresolved,
            NodeIdResolver.Resolve(new NodeRef("4", "  ", 1, NodeIdKind.String), Table()).Kind);
    }

    [Fact]
    public void ResolveAll_reports_every_node_of_every_service_and_counts_the_kinds()
    {
        var model = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), Mtp11Profile.Instance).Value!;

        var report = NodeIdResolver.ResolveAll(model, Table());

        var expected = model.Services.Sum(s => s.Nodes.Count);
        Assert.Equal(expected, report.ByKey.Count);
        Assert.Equal(expected,
            report.ResolvedByUriCount + report.ResolvedByBakedIndexCount + report.UnresolvedCount);

        // DrillingModule bakes in index 4 for every node, so against this table they all land there.
        Assert.Equal(expected, report.ResolvedByBakedIndexCount);
    }

    [Fact]
    public void ResolveAll_keys_are_stable_and_service_scoped()
    {
        var model = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), Mtp11Profile.Instance).Value!;
        var service = model.Services[0];

        var report = NodeIdResolver.ResolveAll(model, Table());

        Assert.True(report.ByKey.ContainsKey(NodeResolutionReport.Key(service.RefId, "StateCur")));
    }

    [Fact]
    public void The_two_conformant_fixtures_exercise_both_resolution_branches()
    {
        // DrillingModule bakes in index 4 on all 447 items; StampingModule names a URI on all 59.
        // Against a table that contains that URI, they must take different branches.
        var drillingModule = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), Mtp11Profile.Instance).Value!;
        var stampingModule = MtpModelExtractor.Extract(FixtureLoader.StampingModule(), Mtp11Profile.Instance).Value!;
        var table = new NamespaceTable(
            ["http://opcfoundation.org/UA/", "urn:one", "urn:two", "urn:three",
             "CODESYSSPV3/3S/IecVarAccess_Oliver"]);

        var baked = NodeIdResolver.ResolveAll(drillingModule, table);
        var byUri = NodeIdResolver.ResolveAll(stampingModule, table);

        Assert.Equal(baked.ByKey.Count, baked.ResolvedByBakedIndexCount);
        Assert.Equal(0, baked.ResolvedByUriCount);

        Assert.Equal(byUri.ByKey.Count, byUri.ResolvedByUriCount);
        Assert.Equal(0, byUri.ResolvedByBakedIndexCount);
    }
}
