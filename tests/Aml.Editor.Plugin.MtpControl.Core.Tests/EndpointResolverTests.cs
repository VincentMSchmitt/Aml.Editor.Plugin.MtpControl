using System;
using System.IO;
using System.Text;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Engine.CAEX;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class EndpointResolverTests
{
    [Fact]
    public void Resolves_the_declared_endpoint_from_DrillingModule()
    {
        var candidates = EndpointResolver.Resolve(FixtureLoader.DrillingModule(), Mtp11Profile.Instance);

        var only = Assert.Single(candidates);
        Assert.Equal("opc.tcp://localhost:4840", only.Url);
        Assert.Equal("CPX_CEC", only.ElementName);
        Assert.False(string.IsNullOrWhiteSpace(only.ElementId));
    }

    [Fact]
    public void Resolves_the_declared_endpoint_from_StampingModule()
    {
        var candidates = EndpointResolver.Resolve(FixtureLoader.StampingModule(), Mtp11Profile.Instance);

        var only = Assert.Single(candidates);
        Assert.Equal("opc.tcp://192.168.2.20:4840", only.Url);
    }

    [Fact]
    public void Returns_empty_rather_than_throwing_when_no_server_is_declared()
    {
        // A document with no CommunicationSet at all — the "this MTP declares no endpoint" case,
        // which the panel must present as an empty editable field, not an error.
        var empty = CAEXDocument.New_CAEXDocument();
        empty.CAEXFile.InstanceHierarchy.Append("ModuleTypePackage");

        Assert.Empty(EndpointResolver.Resolve(empty, Mtp11Profile.Instance));
    }

    /// <summary>
    /// Both real fixtures declare exactly one OPC UA server (spec §6.2, §9), so the
    /// multiple-declared-servers case — the user must pick one via
    /// <see cref="Aml.Editor.Plugin.MtpControl.Core.Mtp.PeaModel.EndpointCandidates"/> — is
    /// synthesised here by adding a second, minimal <c>OPCUAServer</c> element as a sibling of
    /// StampingModule's real one.
    /// </summary>
    [Fact]
    public void Two_declared_servers_both_come_back_as_candidates()
    {
        const string anchorId = "0bc15954-a0c3-470d-ac18-756a05eac44c";
        const string closeTag = "</InternalElement>";
        const string secondServer =
            "\n          <InternalElement Name=\"SecondServer\" " +
            "RefBaseSystemUnitPath=\"MTPCommunicationSUCLib/ServerAssembly/OPCUAServer\" " +
            "ID=\"22222222-2222-2222-2222-222222222222\">\n" +
            "            <Attribute Name=\"Endpoint\" Unit=\"\" AttributeDataType=\"xs:string\">\n" +
            "              <Value>opc.tcp://192.168.2.99:4840</Value>\n" +
            "            </Attribute>\n" +
            "          </InternalElement>";

        var text = File.ReadAllText(FixtureLoader.Path("StampingModule.aml"));
        var markerIndex = text.IndexOf(anchorId, StringComparison.Ordinal);
        Assert.True(markerIndex >= 0, "fixture no longer contains the expected OPCUAServer anchor");

        var closeIndex = text.IndexOf(closeTag, markerIndex, StringComparison.Ordinal);
        var insertAt = closeIndex + closeTag.Length;

        var mutated = string.Concat(text.AsSpan(0, insertAt), secondServer, text.AsSpan(insertAt));

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(mutated));
        var document = CAEXDocument.LoadFromStream(stream);

        var candidates = EndpointResolver.Resolve(document, Mtp11Profile.Instance);

        Assert.Equal(2, candidates.Count);
        Assert.Contains(candidates, c => c.Url == "opc.tcp://192.168.2.20:4840");
        Assert.Contains(candidates, c => c.Url == "opc.tcp://192.168.2.99:4840");
    }
}
