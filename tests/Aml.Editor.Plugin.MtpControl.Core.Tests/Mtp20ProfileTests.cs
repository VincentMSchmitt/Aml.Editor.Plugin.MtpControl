using System;
using System.IO;
using System.Linq;
using System.Text;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// The MTP 2.0 profile: DataAssemblies and servers are found by following <c>AspectSetReference</c> to the
/// InstanceHierarchy whose <b>ID</b> matches — never by hierarchy name — and write permission comes from
/// <c>AccessInfo</c> in the DataAssembly class library, walking the <c>RefBaseClassPath</c> chain.
/// <c>TiaBohrmodul_Mtp20</c> is the real file; <c>Mtp20_NoAccessInfo</c> is hand-written for the access chain.
/// </summary>
public class Mtp20ProfileTests
{
    private const string Tia20 = "TiaBohrmodul_Mtp20.aml";

    // The three aspect hierarchies of the TIA 2.0 export, by their IDs.
    private const string ServerAssembliesId = "2091aa3d-c65f-40ab-8015-3edd79b570cf";
    private const string DataAssembliesId = "4fb6e174-639a-4a0f-82f1-525b742bc00d";
    private const string ServicesId = "3eed696a-de7d-489d-80ae-06ee5fb41d90";

    [Fact]
    public void The_2_0_profile_names_the_2_0_class_paths()
    {
        var profile = Mtp20Profile.Instance;

        Assert.Equal(MtpVersion.Mtp20, profile.Version);
        Assert.Equal("MTP V2.0.0", profile.CitedStandard);
        Assert.Equal("MTPDataAssemblySUCLib/DataAssembly/ServiceElement/ServiceControl", profile.ServiceControlSuc);
        Assert.Equal("MTPDataAssemblySUCLib/DataAssembly/ServiceElement/ProcedureHealthView", profile.ProcedureHealthViewSuc);
        Assert.Equal("MTPServerAssemblyICLib/DataItem/OPCUAItem", profile.OpcUaItemClass);
        Assert.Equal("MTPServerAssemblySUCLib/ServerAssembly/OPCUAServer", profile.OpcUaServerSuc);
    }

    [Fact]
    public void Aspect_hierarchies_are_matched_by_ID_not_by_name()
    {
        // Swap the names of the DataAssemblies and ServerAssemblies hierarchies and rename Services. A lookup
        // by name would now read the wrong hierarchy, or none; a lookup by ID is unaffected.
        var document = Mutate(Tia20, text => text
            .Replace($"<InstanceHierarchy Name=\"ServerAssemblies\" ID=\"{ServerAssembliesId}\"",
                $"<InstanceHierarchy Name=\"DataAssemblies\" ID=\"{ServerAssembliesId}\"", StringComparison.Ordinal)
            .Replace($"<InstanceHierarchy Name=\"DataAssemblies\" ID=\"{DataAssembliesId}\"",
                $"<InstanceHierarchy Name=\"ServerAssemblies\" ID=\"{DataAssembliesId}\"", StringComparison.Ordinal)
            .Replace($"<InstanceHierarchy Name=\"Services\" ID=\"{ServicesId}\"",
                $"<InstanceHierarchy Name=\"Renamed\" ID=\"{ServicesId}\"", StringComparison.Ordinal));

        var model = Extract(document);

        Assert.Empty(model.Warnings);
        var service = Assert.Single(model.Services);
        Assert.Equal(42, service.Nodes.Count);
        Assert.Equal("opc.tcp://192.168.0.1:4840", Assert.Single(model.EndpointCandidates).Url);
    }

    [Fact]
    public void DataAssemblies_come_only_from_the_referenced_hierarchy()
    {
        var document = Mutate(Tia20, text => ReplaceOnce(text, $"{DataAssembliesId}</Value>", $"{Dangling}</Value>"));

        var moduleTypePackage = document.CAEXFile.InstanceHierarchy
            .SelectMany(h => h.Descendants<InternalElementType>())
            .First(e => e.RefBaseSystemUnitPath == MtpProfile.ModuleTypePackageSuc);
        var located = Mtp20Profile.Instance.LocateDataAssemblies(document, moduleTypePackage);
        var model = Extract(document);

        Assert.Empty(located);
        Assert.Empty(Assert.Single(model.Services).Nodes);
        Assert.Contains(model.Warnings, w => w.StartsWith("MTP V2.0.0 Part 1 §11.2", StringComparison.Ordinal)
                                             && w.Contains("DataAssemblySet", StringComparison.Ordinal)
                                             && w.Contains(Dangling, StringComparison.Ordinal));
    }

    [Fact]
    public void Servers_come_only_from_the_referenced_hierarchy()
    {
        var document = Mutate(Tia20, text => ReplaceOnce(text, $"{ServerAssembliesId}</Value>", $"{Dangling}</Value>"));

        var model = Extract(document);

        Assert.Empty(EndpointResolver.Resolve(document, Mtp20Profile.Instance));
        Assert.Empty(model.EndpointCandidates);
        Assert.Contains(model.Warnings, w => w.StartsWith("MTP V2.0.0 Part 1 §11.2", StringComparison.Ordinal)
                                             && w.Contains("ServerAssemblySet", StringComparison.Ordinal));
    }

    [Fact]
    public void AccessInfo_is_read_from_the_class_and_inherited_down_the_base_class_chain()
    {
        var service = Assert.Single(Extract(FixtureLoader.Load("Mtp20_NoAccessInfo.aml")).Services);

        Assert.Equal(1, service.Nodes["StateCur"].Access);
        Assert.Equal(3, service.Nodes["CommandOp"].Access);
        Assert.Equal(1, service.Nodes["WQC"].Access); // declared on ServiceElement, the base of ServiceControl
    }

    [Fact]
    public void A_variable_without_AccessInfo_is_read_only_with_a_warning_naming_it()
    {
        var model = Extract(FixtureLoader.Load("Mtp20_NoAccessInfo.aml"));

        Assert.Equal(0, Assert.Single(model.Services).Nodes["CommandEn"].Access);

        var warning = Assert.Single(model.Warnings);
        Assert.Contains("Service 'Mix'", warning, StringComparison.Ordinal);
        Assert.Contains("CommandEn", warning, StringComparison.Ordinal);
        Assert.Contains("read-only", warning, StringComparison.Ordinal);
        Assert.DoesNotContain("StateCur", warning, StringComparison.Ordinal);
        Assert.DoesNotContain("WQC", warning, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_DataAssembly_class_library_makes_every_variable_read_only_with_one_warning_per_owner()
    {
        var document = Mutate(Tia20, text => ReplaceOnce(text,
            "<SystemUnitClassLib Name=\"MTPDataAssemblySUCLib\">", "<SystemUnitClassLib Name=\"SomeOtherSUCLib\">"));

        var model = Extract(document);
        var service = Assert.Single(model.Services);
        var procedure = Assert.Single(service.Procedures);

        Assert.All(service.Nodes.Values.Concat(procedure.Nodes.Values), node => Assert.Equal(0, node.Access));
        Assert.Equal(2, model.Warnings.Count(w => w.Contains("read-only", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_1_1_class_path_in_a_2_0_file_is_reported_against_the_2_0_library()
    {
        var document = Mutate(Tia20, text => ReplaceOnce(text,
            "RefBaseSystemUnitPath=\"MTPDataAssemblySUCLib/DataAssembly/ServiceElement/ServiceControl\"",
            "RefBaseSystemUnitPath=\"MTPDataObjectSUCLib/DataAssembly/ServiceElement/ServiceControl\""));

        var findings = ConformanceChecker.Check(document, Mtp20Profile.Instance);

        var finding = Assert.Single(findings);
        Assert.StartsWith("MTP V2.0.0 Part 3 §8.6.2", finding, StringComparison.Ordinal);
        Assert.Contains("MTPDataObjectSUCLib", finding, StringComparison.Ordinal);
        Assert.Contains("MTPDataAssemblySUCLib", finding, StringComparison.Ordinal);
    }

    [Fact]
    public void A_wrong_procedure_class_path_cites_the_2_0_procedure_definition()
    {
        var document = Mutate(Tia20, text => ReplaceOnce(text,
            "RefBaseSystemUnitPath=\"MTPServiceSUCLib/Service/Procedure\"",
            "RefBaseSystemUnitPath=\"MTPServiceSUCLib/Procedure\""));

        var finding = Assert.Single(ConformanceChecker.Check(document, Mtp20Profile.Instance));

        Assert.StartsWith("MTP V2.0.0 Part 4 §8.5.7 Table 21", finding, StringComparison.Ordinal);
        Assert.Contains("MTPServiceSUCLib/Procedure", finding, StringComparison.Ordinal);
    }

    [Fact]
    public void An_untyped_ID_link_cites_the_2_0_ID_link_concept()
    {
        var document = Mutate(Tia20, text => ReplaceOnce(text,
            "<Attribute Name=\"CommandOp\" AttributeDataType=\"xs:string\" RefAttributeType=\"MTPATLib/IDReferenceType/IDLinkAttributeType\">",
            "<Attribute Name=\"CommandOp\" AttributeDataType=\"xs:string\">"));

        var finding = Assert.Single(ConformanceChecker.Check(document, Mtp20Profile.Instance));

        Assert.StartsWith("MTP V2.0.0 Part 1 §11.3", finding, StringComparison.Ordinal);
        Assert.Contains("1 attribute(s)", finding, StringComparison.Ordinal);
    }

    /// <summary>
    /// The file breaks the two rules that exist for 1.1 only, so a 1.1 rule that runs has something to report.
    /// </summary>
    [Fact]
    public void The_1_1_rules_do_not_run_against_a_2_0_file()
    {
        const string serviceSet =
            "<InternalElement Name=\"Services\" ID=\"c553ae64-429b-4daf-8d38-127a14e768a7\" RefBaseSystemUnitPath=\"MTPServiceSUCLib/ServiceSet\">";
        var document = Mutate(Tia20, text =>
        {
            var at = text.IndexOf("\"MTPICLib/AspectSetReference\"", text.IndexOf(serviceSet, StringComparison.Ordinal), StringComparison.Ordinal);
            return ReplaceOnce(
                text.Remove(at, "\"MTPICLib/AspectSetReference\"".Length).Insert(at, "\"MTPICLib/SomethingElse\""),
                "RefBaseSystemUnitPath=\"MTPDataAssemblySUCLib/DataAssembly/ServiceElement/ServiceControl\"",
                "RefBaseSystemUnitPath=\"MTPDataObjectSUCLib/DataAssembly/ServiceControl\"");
        });

        var findings = ConformanceChecker.Check(document, Mtp20Profile.Instance);

        Assert.Equal(2, findings.Count);
        Assert.All(findings, f => Assert.StartsWith("MTP V2.0.0 Part", f, StringComparison.Ordinal));
    }

    [Fact]
    public void Every_TIA_2_0_node_takes_its_kind_from_the_2_0_node_id_type()
    {
        var model = Extract(FixtureLoader.Load(Tia20));

        var nodes = model.Services
            .SelectMany(s => s.Nodes.Values.Concat(s.Procedures.SelectMany(p => p.Nodes.Values)))
            .ToList();

        Assert.NotEmpty(nodes);
        Assert.All(nodes, node => Assert.Equal(NodeIdKind.String, node.Kind));
    }

    private const string Dangling = "00000000-0000-4000-8000-0000000dead0";

    private static PeaModel Extract(CAEXDocument document)
    {
        var result = MtpModelExtractor.Extract(document, Mtp20Profile.Instance);
        Assert.True(result.IsOk, result.Error);
        return result.Value!;
    }

    private static CAEXDocument Mutate(string fixture, Func<string, string> change)
    {
        var text = File.ReadAllText(FixtureLoader.Path(fixture));
        var mutated = change(text);
        Assert.NotEqual(text, mutated);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(mutated));
        return CAEXDocument.LoadFromStream(stream);
    }

    private static string ReplaceOnce(string text, string oldValue, string newValue)
    {
        var at = text.IndexOf(oldValue, StringComparison.Ordinal);
        Assert.True(at >= 0, $"fixture no longer contains '{oldValue}'");
        Assert.True(text.IndexOf(oldValue, at + oldValue.Length, StringComparison.Ordinal) < 0,
            $"fixture contains '{oldValue}' more than once");

        return string.Concat(text.AsSpan(0, at), newValue, text.AsSpan(at + oldValue.Length));
    }
}
