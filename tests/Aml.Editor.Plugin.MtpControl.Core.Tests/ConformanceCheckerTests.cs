using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class ConformanceCheckerTests
{
    [Theory]
    [InlineData("Bohrmodul_new.aml")]
    [InlineData("Stempelmodul.aml")]
    [InlineData("Compressor_0.0.1_2.0.0.aml")]
    [InlineData("Electrolyzer_0.0.1_1.0.0.aml")]
    [InlineData("Rectifier_0.0.1_1.0.0.aml")]
    [InlineData("WaterTreatment_0.0.1_1.0.0.aml")]
    public void Conformant_fixtures_produce_no_findings(string file)
        => Assert.Empty(ConformanceChecker.Check(FixtureLoader.Load(file)));

    [Theory]
    [InlineData("HP_SeparatorType.aml")]
    [InlineData("LP_SeparatorType.aml")]
    [InlineData("MP_SeparatorType.aml")]
    [InlineData("OW_SeparatorType.aml")]
    public void Separators_are_flagged_only_for_the_procedure_class(string file)
    {
        var findings = ConformanceChecker.Check(FixtureLoader.Load(file));

        var only = Assert.Single(findings);
        Assert.Contains("MTPServiceSUCLib/Procedure", only);
        Assert.Contains("MTPServiceSUCLib/Service/Procedure", only);
    }

    [Theory]
    [InlineData("BP11_BP.aml")]
    [InlineData("BP12_BP.aml")]
    [InlineData("BP13_BP.aml")]
    [InlineData("BP21_BP.aml")]
    [InlineData("KW06_KW.aml")]
    [InlineData("RP04_RP.aml")]
    public void Dialect_C_fixtures_are_flagged_for_all_four_deviations(string file)
    {
        var findings = ConformanceChecker.Check(FixtureLoader.Load(file));
        var all = string.Join("\n", findings);

        Assert.Equal(4, findings.Count);
        Assert.Contains("AspectSetReference", all);      // deviation 1
        Assert.Contains("ServiceProcedure", all);        // deviation 2
        Assert.Contains("ServiceElement/ServiceControl", all); // deviation 3
        Assert.Contains("IDLinkAttributeType", all);     // deviation 4
    }

    [Fact]
    public void The_aspect_reference_finding_explains_why_no_services_appear()
    {
        // Deviation 1 breaks the chain at its first hop, so this warning is the only thing
        // standing between the user and an inexplicably empty panel.
        var findings = ConformanceChecker.Check(FixtureLoader.Load("BP11_BP.aml"));

        var aspect = Assert.Single(findings, f => f.Contains("AspectSetReference"));
        Assert.Contains("refURI", aspect);
        Assert.Contains("no services", aspect, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Findings_reach_the_model_through_Warnings()
    {
        var model = MtpModelExtractor.Extract(FixtureLoader.Load("BP11_BP.aml")).Value!;

        Assert.Equal(4, model.Warnings.Count(w => w.Contains("VDI/VDE/NAMUR 2658")));
        Assert.Empty(MtpModelExtractor.Extract(FixtureLoader.Load("Bohrmodul_new.aml")).Value!.Warnings);
    }
}
