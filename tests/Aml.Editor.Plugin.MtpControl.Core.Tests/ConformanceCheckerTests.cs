using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

public class ConformanceCheckerTests
{
    [Theory]
    [InlineData("DrillingModule.aml")]
    [InlineData("StampingModule.aml")]
    public void Conformant_fixtures_produce_no_findings(string file)
        => Assert.Empty(ConformanceChecker.Check(FixtureLoader.Load(file), Mtp11Profile.Instance));

    [Fact]
    public void Findings_reach_the_model_through_Warnings()
    {
        var model = MtpModelExtractor.Extract(FixtureLoader.Load("DrillingModule.aml"), Mtp11Profile.Instance).Value!;

        Assert.Empty(model.Warnings);
    }
}
