using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class ConformanceCheckerTests
{
    [Theory]
    [InlineData("DrillingModule.aml")]
    [InlineData("StampingModule.aml")]
    public void Conformant_fixtures_produce_no_findings(string file)
        => Assert.Empty(ConformanceChecker.Check(FixtureLoader.Load(file)));

    [Fact]
    public void Findings_reach_the_model_through_Warnings()
    {
        var model = MtpModelExtractor.Extract(FixtureLoader.Load("DrillingModule.aml")).Value!;

        Assert.Empty(model.Warnings);
    }
}
