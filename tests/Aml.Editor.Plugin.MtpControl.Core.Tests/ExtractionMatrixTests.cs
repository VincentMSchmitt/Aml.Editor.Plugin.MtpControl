using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// Every example MTP, run through extraction. This is the regression net for the parser: the
/// numbers below were measured from the files themselves, so a change in behaviour on ANY vendor's
/// export shows up here rather than being discovered against a real PEA.
///
/// Ten of the sixteen files are not standard-conformant (spec §3.5). Their reduced numbers are
/// asserted deliberately — they record what a conformant reader legitimately produces from a
/// non-conformant file, and must NOT be "fixed" by teaching the extractor vendor dialects.
/// </summary>
public class ExtractionMatrixTests
{
    public static TheoryData<string, int, int, int, string> Fixtures => new()
    {
        // file, services, procedures, total nodes, endpoints (comma-joined, in document order)
        { "Bohrmodul_new.aml",              5, 7, 210, "opc.tcp://localhost:4840" },
        { "Stempelmodul.aml",               1, 1,  42, "opc.tcp://192.168.2.20:4840" },
        { "Compressor_0.0.1_2.0.0.aml",     2, 3,  84, "opc.tcp://192.168.0.1:4840"  },
        { "Electrolyzer_0.0.1_1.0.0.aml",   1, 1,  42, "opc.tcp://192.168.0.7:4840"  },
        { "Rectifier_0.0.1_1.0.0.aml",      1, 1,  42, "opc.tcp://192.168.0.3:4840"  },
        { "WaterTreatment_0.0.1_1.0.0.aml", 1, 2,  42, "opc.tcp://192.168.0.5:4840"  },
        { "HP_SeparatorType.aml",           7, 0, 266, "opc.tcp://127.0.0.1:48050"   },
        { "LP_SeparatorType.aml",           7, 0, 266, "opc.tcp://127.0.0.1:48050"   },
        // The real multiple-declared-servers fixture: two OPCUAServer siblings in one SourceList.
        // Spec §6.2 treats this as a normal, legal case the user picks between — do not "fix"
        // this back down to a single endpoint.
        { "MP_SeparatorType.aml",           7, 0, 266, "opc.tcp://172.16.1.100:48050,opc.tcp://127.0.0.1:48050"},
        { "OW_SeparatorType.aml",           4, 0, 152, "opc.tcp://127.0.0.1:48050"   },
        { "BP11_BP.aml",                    0, 0,   0, "opc.tcp://172.16.1.101:48050"},
        { "BP12_BP.aml",                    0, 0,   0, "opc.tcp://172.16.1.101:48050"},
        { "BP13_BP.aml",                    0, 0,   0, "opc.tcp://172.16.1.102:48050"},
        { "BP21_BP.aml",                    0, 0,   0, "opc.tcp://172.16.1.102:48050"},
        { "KW06_KW.aml",                    0, 0,   0, "opc.tcp://172.16.1.102:48050"},
        { "RP04_RP.aml",                    0, 0,   0, "opc.tcp://172.16.1.101:48050"},
    };

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Extraction_matches_the_measured_shape(
        string file, int services, int procedures, int nodes, string endpoints)
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.Load(file));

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

        var result = MtpModelExtractor.Extract(FixtureLoader.Load(file));

        Assert.True(result.IsOk, $"{file}: {result.Error}");
        Assert.False(string.IsNullOrWhiteSpace(result.Value!.ModuleName), $"{file} has no module name");
    }

    /// <summary>
    /// Selection (spec 2026-08-15) resolves a row back to its CAEX element by this id. Asserted as
    /// "present", not against literal ids: the ids are vendor GUIDs, and transcribing sixteen
    /// fixtures' worth of them into the test would record the files rather than the behaviour.
    /// </summary>
    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Every_extracted_service_carries_its_element_id(
        string file, int services, int procedures, int nodes, string endpoints)
    {
        _ = services; _ = procedures; _ = nodes; _ = endpoints;

        var model = MtpModelExtractor.Extract(FixtureLoader.Load(file)).Value!;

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

        var model = MtpModelExtractor.Extract(FixtureLoader.Load(file)).Value!;
        var conformance = model.Warnings.Where(w => w.Contains("VDI/VDE/NAMUR 2658")).ToList();

        // A file that yields no services MUST say why — that is the whole point of the diagnostic.
        if (services == 0) Assert.NotEmpty(conformance);

        // And a file that extracts cleanly must not cry wolf.
        if (file is "Bohrmodul_new.aml" or "Stempelmodul.aml") Assert.Empty(conformance);
    }

    [Fact]
    public void Every_conformant_fixture_resolves_the_full_control_surface()
    {
        // The variables §7.2 binds. Only the conformant files are expected to carry all of them;
        // this is the assertion that would catch a regression in the resolution chain itself.
        string[] required =
        [
            "StateCur", "CommandEn", "CommandOp",
            "ProcedureCur", "ProcedureReq", "ProcedureOp",
            "StateChannel", "StateOpOp", "StateAutOp",
            "SrcChannel", "SrcIntOp", "SrcExtOp",
            "WQC", "OSLevel"
        ];

        string[] conformant =
        [
            "Bohrmodul_new.aml", "Stempelmodul.aml", "Compressor_0.0.1_2.0.0.aml",
            "Electrolyzer_0.0.1_1.0.0.aml", "Rectifier_0.0.1_1.0.0.aml",
            "WaterTreatment_0.0.1_1.0.0.aml"
        ];

        foreach (var file in conformant)
        {
            var model = MtpModelExtractor.Extract(FixtureLoader.Load(file)).Value!;

            Assert.All(model.Services, service =>
                Assert.All(required, name =>
                    Assert.True(service.Nodes.ContainsKey(name),
                        $"{file}: service '{service.ElementName}' is missing {name}")));
        }
    }

    [Fact]
    public void Endpoint_resolution_succeeds_on_every_fixture_including_non_conformant_ones()
    {
        foreach (var row in Fixtures)
        {
            var file = (string)row[0];
            var expected = (string)row[4];

            var candidates = EndpointResolver.Resolve(FixtureLoader.Load(file));

            Assert.Equal(expected, string.Join(',', candidates.Select(c => c.Url)));
        }
    }
}
