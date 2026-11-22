using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Aml.Engine.CAEX;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// The extractor, the endpoint resolver and the conformance checker read everything version-specific
/// through the <see cref="MtpProfile"/> they are handed. Each fact swaps one step of the 1.1 profile and
/// shows the result follows it — proof the seam is real, not a constant that happens to match.
/// </summary>
public class MtpProfileSeamTests
{
    [Fact]
    public void The_1_1_profile_names_the_VDI_2658_class_paths()
    {
        var profile = Mtp11Profile.Instance;

        Assert.Equal(MtpVersion.Mtp11, profile.Version);
        Assert.Equal("VDI/VDE/NAMUR 2658", profile.CitedStandard);
        Assert.Equal("MTPDataObjectSUCLib/DataAssembly/ServiceElement/ServiceControl", profile.ServiceControlSuc);
        Assert.Equal("MTPDataObjectSUCLib/DataAssembly/ServiceElement/ProcedureHealthView", profile.ProcedureHealthViewSuc);
        Assert.Equal("MTPCommunicationICLib/DataItem/OPCUAItem", profile.OpcUaItemClass);
        Assert.Equal("MTPCommunicationSUCLib/ServerAssembly/OPCUAServer", profile.OpcUaServerSuc);
        Assert.Equal("MTPCommunicationATLib", profile.NodeIdTypeLibPrefix);
    }

    [Fact]
    public void Service_instances_are_found_only_among_the_located_data_assemblies()
    {
        var profile = new TestProfile { DataAssemblies = (_, _) => [] };

        var model = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), profile).Value!;

        Assert.Equal(5, model.Services.Count);
        Assert.All(model.Services, s => Assert.Empty(s.Nodes));
        Assert.All(model.Services, s => Assert.All(s.Procedures, p => Assert.Empty(p.Nodes)));
        Assert.Equal(5, model.Warnings.Count(w => w.Contains("no ServiceControl instance", StringComparison.Ordinal)));
    }

    [Fact]
    public void Access_is_read_through_the_profile()
    {
        var profile = new TestProfile { Access = (_, _, _) => 7 };

        var model = MtpModelExtractor.Extract(FixtureLoader.StampingModule(), profile).Value!;

        var nodes = model.Services.SelectMany(s => s.Nodes.Values).ToList();
        Assert.NotEmpty(nodes);
        Assert.All(nodes, n => Assert.Equal(7, n.Access));
    }

    [Fact]
    public void Endpoints_come_from_the_located_servers()
    {
        var profile = new TestProfile { Servers = (_, _) => [] };

        Assert.Empty(EndpointResolver.Resolve(FixtureLoader.DrillingModule(), profile));
        Assert.Empty(MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), profile).Value!.EndpointCandidates);
    }

    [Fact]
    public void Conformance_findings_cite_the_profile_standard()
    {
        var text = File.ReadAllText(FixtureLoader.Path("StampingModule.aml"))
            .Replace("\"MTPServiceSUCLib/Service/Procedure\"", "\"MTPServiceSUCLib/Procedure\"", StringComparison.Ordinal);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var document = CAEXDocument.LoadFromStream(stream);

        var finding = Assert.Single(ConformanceChecker.Check(document, new TestProfile { Standard = "TEST-STD" }));

        Assert.StartsWith("TEST-STD Blatt 4 Table 30", finding, StringComparison.Ordinal);
    }

    /// <summary>The 1.1 profile with any one step replaceable.</summary>
    private sealed class TestProfile : MtpProfile
    {
        private static readonly Mtp11Profile Base = Mtp11Profile.Instance;

        public Func<CAEXDocument, InternalElementType, IEnumerable<InternalElementType>> DataAssemblies { get; init; } =
            Base.LocateDataAssemblies;

        public Func<CAEXDocument, InternalElementType, IEnumerable<InternalElementType>> Servers { get; init; } =
            Base.LocateServers;

        public Func<ExternalInterfaceType, InternalElementType, AttributeType, byte> Access { get; init; } =
            Base.ResolveAccess;

        public string Standard { get; init; } = Base.CitedStandard;

        public override MtpVersion Version => Base.Version;
        public override string CitedStandard => Standard;
        public override string ServiceControlSuc => Base.ServiceControlSuc;
        public override string ProcedureHealthViewSuc => Base.ProcedureHealthViewSuc;
        public override string OpcUaItemClass => Base.OpcUaItemClass;
        public override string OpcUaServerSuc => Base.OpcUaServerSuc;
        public override string NodeIdTypeLibPrefix => Base.NodeIdTypeLibPrefix;

        public override IEnumerable<InternalElementType> LocateDataAssemblies(
            CAEXDocument document, InternalElementType moduleTypePackage) => DataAssemblies(document, moduleTypePackage);

        public override IEnumerable<InternalElementType> LocateServers(
            CAEXDocument document, InternalElementType moduleTypePackage) => Servers(document, moduleTypePackage);

        public override byte ResolveAccess(
            ExternalInterfaceType item, InternalElementType owner, AttributeType variable) => Access(item, owner, variable);
    }
}
