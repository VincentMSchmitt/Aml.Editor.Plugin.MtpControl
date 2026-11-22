using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// Every releasable example MTP, run through extraction. This is the regression net for the
/// parser: the numbers below were measured from the files themselves, so a change in behaviour
/// on either fixture shows up here rather than being discovered against a real PEA.
///
/// The suite originally carried sixteen vendor and customer export fixtures, ten of them
/// non-standard-conformant, giving broader regression coverage of vendor dialects. Those
/// fixtures embedded real plant OPC UA endpoints and vendor module structure and could not be
/// released, so they were removed; only the two fixtures below (both fully conformant) remain.
/// The lost coverage is accepted, not replaced by synthesised substitutes.
/// </summary>
public class ExtractionMatrixTests
{
    public static TheoryData<string, int, int, int, string> Fixtures => new()
    {
        // file, services, procedures, total nodes, endpoints (comma-joined, in document order)
        { "DrillingModule.aml", 5, 7, 210, "opc.tcp://localhost:4840" },
        { "StampingModule.aml", 1, 1,  42, "opc.tcp://192.168.2.20:4840" },
        { "TiaBohrmodul_Mtp11.aml", 1, 3, 42, "opc.tcp://192.168.0.1:4840" },
    };

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Extraction_matches_the_measured_shape(
        string file, int services, int procedures, int nodes, string endpoints)
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.Load(file), Mtp11Profile.Instance);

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
        string file, int services, int procedures, int nodes, string endpoints)
    {
        _ = services; _ = procedures; _ = nodes; _ = endpoints;

        var result = MtpModelExtractor.Extract(FixtureLoader.Load(file), Mtp11Profile.Instance);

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
        string file, int services, int procedures, int nodes, string endpoints)
    {
        _ = services; _ = procedures; _ = nodes; _ = endpoints;

        var model = MtpModelExtractor.Extract(FixtureLoader.Load(file), Mtp11Profile.Instance).Value!;

        foreach (var service in model.Services)
        {
            Assert.False(string.IsNullOrWhiteSpace(service.ElementId),
                $"{file}: service '{service.ElementName}' has no element id");
        }
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Non_conformant_fixtures_explain_themselves(
        string file, int services, int procedures, int nodes, string endpoints)
    {
        _ = procedures; _ = nodes; _ = endpoints;

        var model = MtpModelExtractor.Extract(FixtureLoader.Load(file), Mtp11Profile.Instance).Value!;
        var conformance = model.Warnings.Where(w => w.Contains("VDI/VDE/NAMUR 2658")).ToList();

        // A file that yields no services MUST say why — that is the whole point of the diagnostic.
        if (services == 0) Assert.NotEmpty(conformance);

        // And a file that extracts cleanly must not cry wolf.
        if (file is "DrillingModule.aml" or "StampingModule.aml") Assert.Empty(conformance);
    }

    [Fact]
    public void Every_conformant_fixture_resolves_the_full_control_surface()
    {
        // The variables §7.2 binds. Both surviving files are conformant, so both are expected to
        // carry all of them; this is the assertion that would catch a regression in the
        // resolution chain itself.
        string[] required =
        [
            "StateCur", "CommandEn", "CommandOp",
            "ProcedureCur", "ProcedureReq", "ProcedureOp",
            "StateChannel", "StateOpOp", "StateAutOp",
            "SrcChannel", "SrcIntOp", "SrcExtOp",
            "WQC", "OSLevel"
        ];

        string[] conformant = ["DrillingModule.aml", "StampingModule.aml"];

        foreach (var file in conformant)
        {
            var model = MtpModelExtractor.Extract(FixtureLoader.Load(file), Mtp11Profile.Instance).Value!;

            Assert.All(model.Services, service =>
                Assert.All(required, name =>
                    Assert.True(service.Nodes.ContainsKey(name),
                        $"{file}: service '{service.ElementName}' is missing {name}")));
        }
    }

    /// <summary>
    /// The TIA Portal 1.1 export declares no node-ID attribute type on its <c>Identifier</c>s, so before the
    /// <c>AttributeDataType</c> fallback every node came out <see cref="NodeIdKind.Unknown"/> and none could
    /// be bound. This is the regression for that.
    /// </summary>
    [Fact]
    public void Every_TIA_1_1_service_node_gets_a_node_id_kind()
    {
        var model = MtpModelExtractor.Extract(FixtureLoader.Load("TiaBohrmodul_Mtp11.aml"), Mtp11Profile.Instance).Value!;

        var nodes = model.Services.SelectMany(s => s.Nodes.Values).ToList();

        Assert.Equal(42, nodes.Count);
        Assert.All(nodes, node => Assert.NotEqual(NodeIdKind.Unknown, node.Kind));
    }

    [Fact]
    public void Endpoint_resolution_succeeds_on_every_fixture_including_non_conformant_ones()
    {
        foreach (var row in Fixtures)
        {
            var file = (string)row[0];
            var expected = (string)row[4];

            var candidates = EndpointResolver.Resolve(FixtureLoader.Load(file), Mtp11Profile.Instance);

            Assert.Equal(expected, string.Join(',', candidates.Select(c => c.Url)));
        }
    }
}
