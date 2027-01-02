using System.Text;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// Every releasable example MTP, run through extraction with the profile of the version it is. This is the
/// regression net for the parser: the numbers below were measured from the files themselves, so a change in
/// behaviour on any fixture shows up here rather than being discovered against a real PEA.
///
/// The suite originally carried sixteen vendor and customer export fixtures, ten of them
/// non-standard-conformant, giving broader regression coverage of vendor dialects. Those
/// fixtures embedded real plant OPC UA endpoints and vendor module structure and could not be
/// released, so they were removed. The lost coverage is accepted, not replaced by synthesised
/// substitutes. What remains: the two conformant CODESYS exports, and one TIA Portal project
/// exported once as MTP 1.1 and once as MTP 2.0.
/// </summary>
public class ExtractionMatrixTests
{
    public static TheoryData<string, MtpVersion, int, int, int, string> Fixtures => new()
    {
        // file, version, services, procedures, total service nodes, endpoints (comma-joined, in document order)
        { "DrillingModule.aml", MtpVersion.Mtp11, 5, 7, 210, "opc.tcp://localhost:4840" },
        { "StampingModule.aml", MtpVersion.Mtp11, 1, 1, 42, "opc.tcp://192.168.2.20:4840" },
        { "TiaBohrmodul_Mtp11.aml", MtpVersion.Mtp11, 1, 3, 42, "opc.tcp://192.168.0.1:4840" },
        { "TiaBohrmodul_Mtp20.aml", MtpVersion.Mtp20, 1, 1, 42, "opc.tcp://192.168.0.1:4840" },
    };

    /// <summary>The fixtures that conform to their version's standard and must extract without a finding.</summary>
    public static TheoryData<string, MtpVersion> Conformant => new()
    {
        { "DrillingModule.aml", MtpVersion.Mtp11 },
        { "StampingModule.aml", MtpVersion.Mtp11 },
        { "TiaBohrmodul_Mtp20.aml", MtpVersion.Mtp20 },
    };

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Extraction_matches_the_measured_shape(
        string file, MtpVersion version, int services, int procedures, int nodes, string endpoints)
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.Load(file), ProfileFor(version));

        Assert.True(result.IsOk, $"{file}: {result.Error}");
        var model = result.Value!;

        Assert.Equal(services, model.Services.Count);
        Assert.Equal(procedures, model.Services.Sum(s => s.Procedures.Count));
        Assert.Equal(nodes, model.Services.Sum(s => s.Nodes.Count));
        Assert.Equal(endpoints, string.Join(',', model.EndpointCandidates.Select(e => e.Url)));
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Extraction_never_throws_and_always_reports_a_module_name(
        string file, MtpVersion version, int services, int procedures, int nodes, string endpoints)
    {
        _ = services; _ = procedures; _ = nodes; _ = endpoints;

        var result = MtpModelExtractor.Extract(FixtureLoader.Load(file), ProfileFor(version));

        Assert.True(result.IsOk, $"{file}: {result.Error}");
        Assert.False(string.IsNullOrWhiteSpace(result.Value!.ModuleName), $"{file} has no module name");
    }

    /// <summary>
    /// Selection (spec 2026-08-15) resolves a row back to its CAEX element by this id. Asserted as
    /// "present", not against literal ids: the ids are vendor GUIDs, and transcribing them into
    /// the test would record the files rather than the behaviour.
    /// </summary>
    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Every_extracted_service_carries_its_element_id(
        string file, MtpVersion version, int services, int procedures, int nodes, string endpoints)
    {
        _ = services; _ = procedures; _ = nodes; _ = endpoints;

        var model = MtpModelExtractor.Extract(FixtureLoader.Load(file), ProfileFor(version)).Value!;

        foreach (var service in model.Services)
        {
            Assert.False(string.IsNullOrWhiteSpace(service.ElementId),
                $"{file}: service '{service.ElementName}' has no element id");
        }
    }

    /// <summary>
    /// A file that yields no services must say why: that is the whole point of the diagnostic. Every fixture has
    /// services, so the service set's reference to its hierarchy is broken here.
    /// </summary>
    [Theory]
    [InlineData("StampingModule.aml", MtpVersion.Mtp11, "VDI/VDE/NAMUR 2658 Blatt 1 §8.3")]
    [InlineData("TiaBohrmodul_Mtp20.aml", MtpVersion.Mtp20, "MTP V2.0.0 Part 1 §11.2")]
    public void A_file_that_yields_no_services_explains_itself(string file, MtpVersion version, string clause)
    {
        const string reference = "RefBaseClassPath=\"MTPICLib/AspectSetReference\"";
        var text = File.ReadAllText(FixtureLoader.Path(file));
        var serviceSet = text.IndexOf("RefBaseSystemUnitPath=\"MTPServiceSUCLib/ServiceSet\"", StringComparison.Ordinal);
        Assert.True(serviceSet >= 0, "fixture no longer contains a ServiceSet");
        var at = text.IndexOf(reference, serviceSet, StringComparison.Ordinal);
        Assert.True(at >= 0, "the ServiceSet no longer carries an AspectSetReference");
        var broken = string.Concat(
            text.AsSpan(0, at), "RefBaseClassPath=\"MTPICLib/SomethingElse\"", text.AsSpan(at + reference.Length));
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(broken));

        var model = MtpModelExtractor.Extract(CAEXDocument.LoadFromStream(stream), ProfileFor(version)).Value!;

        Assert.Empty(model.Services);
        Assert.Contains(model.Warnings, w => w.StartsWith(clause, StringComparison.Ordinal)
                                             && w.Contains("ServiceSet", StringComparison.Ordinal));
        Assert.StartsWith(clause, model.NoServicesReason, StringComparison.Ordinal); // what the empty panel shows
    }

    /// <summary>A finding that did not cost the file its services is no reason for an empty panel.</summary>
    [Fact]
    public void A_file_with_services_or_with_another_finding_has_no_reason_for_an_empty_panel()
    {
        var withServices = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), ProfileFor(MtpVersion.Mtp11)).Value!;
        var otherFinding = withServices with { Services = [], Warnings = ["VDI/VDE/NAMUR 2658 Blatt 5.1 Table 33: …"] };

        Assert.Null(withServices.NoServicesReason);
        Assert.Null(otherFinding.NoServicesReason);
    }

    /// <summary>A file that extracts cleanly must not cry wolf.</summary>
    [Theory]
    [MemberData(nameof(Conformant))]
    public void Conformant_fixtures_extract_with_no_warnings(string file, MtpVersion version)
    {
        var model = MtpModelExtractor.Extract(FixtureLoader.Load(file), ProfileFor(version)).Value!;

        Assert.Empty(model.Warnings);
    }

    /// <summary>
    /// The variables §7.2 binds — the same list in both versions, because the 2.0 runtime keeps every
    /// <c>ServiceControl</c> variable (Part 4 Table 3). This is the assertion that would catch a regression in
    /// the resolution chain itself.
    /// </summary>
    [Theory]
    [MemberData(nameof(Conformant))]
    public void Every_conformant_fixture_resolves_the_full_control_surface(string file, MtpVersion version)
    {
        string[] required =
        [
            "StateCur", "CommandEn", "CommandOp",
            "ProcedureCur", "ProcedureReq", "ProcedureOp",
            "StateChannel", "StateOpOp", "StateAutOp",
            "SrcChannel", "SrcIntOp", "SrcExtOp",
            "WQC", "OSLevel"
        ];

        var model = MtpModelExtractor.Extract(FixtureLoader.Load(file), ProfileFor(version)).Value!;

        Assert.All(model.Services, service =>
            Assert.All(required, name =>
                Assert.True(service.Nodes.ContainsKey(name),
                    $"{file}: service '{service.ElementName}' is missing {name}")));
    }

    /// <summary>
    /// The operator commands the panel writes must be writable, and the state it only reads must not be.
    /// In 1.1 that comes from <c>Access</c> on each item; in 2.0 from <c>AccessInfo</c> in the class library.
    /// </summary>
    [Theory]
    [MemberData(nameof(Conformant))]
    public void Every_conformant_fixture_declares_the_operator_commands_writable(string file, MtpVersion version)
    {
        string[] written = ["CommandOp", "ProcedureOp", "StateOffOp", "StateOpOp", "StateAutOp", "SrcIntOp", "SrcExtOp"];
        string[] readOnly = ["StateCur", "CommandEn", "ProcedureCur", "ProcedureReq", "WQC", "StateChannel"];

        var model = MtpModelExtractor.Extract(FixtureLoader.Load(file), ProfileFor(version)).Value!;

        Assert.All(model.Services, service =>
        {
            Assert.All(written, name => Assert.True((service.Nodes[name].Access & 2) != 0,
                $"{file}: service '{service.ElementName}' declares {name} read-only"));
            Assert.All(readOnly, name => Assert.True((service.Nodes[name].Access & 2) == 0,
                $"{file}: service '{service.ElementName}' declares {name} writable"));
        });
    }

    private static MtpProfile ProfileFor(MtpVersion version) => MtpLoader.ProfileFor(version);
}
