using System;
using System.IO;
using System.Linq;
using System.Text;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Aml.Engine.CAEX;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// How an OPC UA item's node-ID kind is decided (VDI/VDE/NAMUR 2658-5.1 Table 33, and the one sanctioned
/// exception to "no dialects"). An explicit derived <c>OPCUA*NodeIDType</c> always wins, whatever library
/// prefix it carries. With no type, or only the base <c>OPCUABaseNodeIDType</c>, the kind comes from the
/// attribute's <c>AttributeDataType</c> — the typing the TIA Portal 1.1 exporter documents in its own
/// attribute description — and the file gets exactly one conformance warning.
///
/// The documents are synthesised from <c>StampingModule</c> (59 items, all explicitly
/// <c>MTPCommunicationATLib/OPCUAStringNodeIDType</c>, no warnings) by rewriting every instance
/// <c>Identifier</c> attribute's opening tag. The one untyped <c>Identifier</c> in that file sits in its
/// interface-class library, outside every instance hierarchy, and is left alone.
/// </summary>
public class NodeKindFallbackTests
{
    private const string IdentifierTag =
        "<Attribute Name=\"Identifier\" Unit=\"\" AttributeDataType=\"xs:string\" "
        + "RefAttributeType=\"MTPCommunicationATLib/OPCUAStringNodeIDType\">";

    private const int StampingItems = 59;

    [Fact]
    public void An_explicit_node_id_type_resolves_with_no_warning()
    {
        var model = Extract(FixtureLoader.StampingModule());

        Assert.Empty(model.Warnings);
        Assert.All(AllNodes(model), node => Assert.Equal(NodeIdKind.String, node.Kind));
    }

    [Fact]
    public void An_explicit_node_id_type_wins_over_AttributeDataType()
    {
        var model = Extract(Rewrite(
            "xs:string", "MTPCommunicationATLib/OPCUANumericNodeIDType"));

        Assert.Empty(model.Warnings);
        Assert.All(AllNodes(model), node => Assert.Equal(NodeIdKind.Numeric, node.Kind));
    }

    [Theory]
    [InlineData("MTPCommunicationATLib/OPCUAStringNodeIDType", NodeIdKind.String)]
    [InlineData("MTPServerAssemblyATLib/OPCUABaseNodeIDType/OPCUAStringNodeIDType", NodeIdKind.String)]
    [InlineData("MTPServerAssemblyATLib/OPCUABaseNodeIDType/OPCUANumericNodeIDType", NodeIdKind.Numeric)]
    [InlineData("MTPServerAssemblyATLib/OPCUABaseNodeIDType/OPCUAGuidNodeIDType", NodeIdKind.Guid)]
    [InlineData("MTPServerAssemblyATLib/OPCUABaseNodeIDType/OPCUAOpaqueNodeIDType", NodeIdKind.Opaque)]
    public void An_explicit_node_id_type_matches_on_its_last_path_segment(string refAttributeType, NodeIdKind expected)
    {
        var model = Extract(Rewrite("xs:string", refAttributeType));

        Assert.Empty(model.Warnings);
        Assert.All(AllNodes(model), node => Assert.Equal(expected, node.Kind));
    }

    [Fact]
    public void A_missing_node_id_type_falls_back_to_AttributeDataType_with_one_warning()
    {
        var model = Extract(Rewrite("xs:string", refAttributeType: null));

        Assert.All(AllNodes(model), node => Assert.Equal(NodeIdKind.String, node.Kind));
        AssertSingleFallbackWarning(model, StampingItems);
    }

    [Fact]
    public void A_base_only_node_id_type_falls_back_to_AttributeDataType_with_one_warning()
    {
        var model = Extract(Rewrite("xs:string", "MTPCommunicationATLib/OPCUABaseNodeIDType"));

        Assert.All(AllNodes(model), node => Assert.Equal(NodeIdKind.String, node.Kind));
        AssertSingleFallbackWarning(model, StampingItems);
    }

    [Theory]
    [InlineData("xs:string", NodeIdKind.String)]
    [InlineData("xs:ID", NodeIdKind.Guid)]
    [InlineData("xs:base64Binary", NodeIdKind.Opaque)]
    [InlineData("xs:Base64Binary", NodeIdKind.Opaque)] // the spelling TIA's own description uses
    [InlineData("xs:int", NodeIdKind.Numeric)]
    [InlineData("xs:integer", NodeIdKind.Numeric)]
    [InlineData("xs:unsignedInt", NodeIdKind.Numeric)]
    [InlineData("xs:long", NodeIdKind.Numeric)]
    [InlineData("xs:unsignedShort", NodeIdKind.Numeric)]
    [InlineData("xs:nonNegativeInteger", NodeIdKind.Numeric)]
    public void The_fallback_maps_each_documented_AttributeDataType(string dataType, NodeIdKind expected)
    {
        var model = Extract(Rewrite(dataType, refAttributeType: null));

        Assert.All(AllNodes(model), node => Assert.Equal(expected, node.Kind));
        AssertSingleFallbackWarning(model, StampingItems);
    }

    [Theory]
    [InlineData("xs:boolean")]
    [InlineData("xs:double")]
    [InlineData("")]
    public void The_fallback_does_not_guess_from_an_unmapped_AttributeDataType(string dataType)
    {
        var model = Extract(Rewrite(dataType, refAttributeType: null));

        Assert.All(AllNodes(model), node => Assert.Equal(NodeIdKind.Unknown, node.Kind));
        var warning = AssertSingleFallbackWarning(model, StampingItems);
        Assert.Contains($"{StampingItems} of them", warning, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unrecognised_derived_node_id_type_stays_unknown_and_is_not_a_fallback()
    {
        // A derived type that is not one of the four is not "no type": the file names something, and
        // reading it from AttributeDataType instead would be guessing past what it says.
        var model = Extract(Rewrite("xs:string", "MTPCommunicationATLib/OPCUAFancyNodeIDType"));

        Assert.All(AllNodes(model), node => Assert.Equal(NodeIdKind.Unknown, node.Kind));
        Assert.DoesNotContain(model.Warnings, w => w.Contains("Table 33", StringComparison.Ordinal));
    }

    [Fact]
    public void The_TIA_1_1_export_resolves_every_node_with_one_fallback_warning()
    {
        var model = Extract(FixtureLoader.Load("TiaBohrmodul_Mtp11.aml"));

        Assert.NotEmpty(AllNodes(model));
        Assert.All(AllNodes(model), node => Assert.Equal(NodeIdKind.String, node.Kind));
        Assert.Single(model.Warnings, w => w.Contains("Table 33", StringComparison.Ordinal));
    }

    private static string AssertSingleFallbackWarning(PeaModel model, int identifiers)
    {
        var warning = Assert.Single(model.Warnings);
        Assert.Contains("VDI/VDE/NAMUR 2658", warning, StringComparison.Ordinal);
        Assert.Contains("Table 33", warning, StringComparison.Ordinal);
        Assert.Contains("AttributeDataType", warning, StringComparison.Ordinal);
        Assert.Contains($"{identifiers} ", warning, StringComparison.Ordinal);
        return warning;
    }

    private static PeaModel Extract(CAEXDocument document)
    {
        var result = MtpModelExtractor.Extract(document, Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);
        return result.Value!;
    }

    private static NodeRef[] AllNodes(PeaModel model) =>
        model.Services
            .SelectMany(s => s.Nodes.Values.Concat(s.Procedures.SelectMany(p => p.Nodes.Values)))
            .ToArray();

    /// <summary>StampingModule with every instance <c>Identifier</c> retyped as given.</summary>
    private static CAEXDocument Rewrite(string dataType, string? refAttributeType)
    {
        var text = File.ReadAllText(FixtureLoader.Path("StampingModule.aml"));
        Assert.Equal(StampingItems, Occurrences(text, IdentifierTag));

        var replacement = refAttributeType is null
            ? $"<Attribute Name=\"Identifier\" Unit=\"\" AttributeDataType=\"{dataType}\">"
            : $"<Attribute Name=\"Identifier\" Unit=\"\" AttributeDataType=\"{dataType}\" RefAttributeType=\"{refAttributeType}\">";

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text.Replace(IdentifierTag, replacement, StringComparison.Ordinal)));
        return CAEXDocument.LoadFromStream(stream);
    }

    private static int Occurrences(string text, string value)
    {
        var count = 0;
        for (var at = text.IndexOf(value, StringComparison.Ordinal); at >= 0;
             at = text.IndexOf(value, at + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
