using System.Text;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;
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
        var text = File.ReadAllText(FixtureLoader.Path("StampingModule.aml"))
            .Replace("\"MTPServiceSUCLib/Service/Procedure\"", "\"MTPServiceSUCLib/Procedure\"", StringComparison.Ordinal);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        var document = CAEXDocument.LoadFromStream(stream);

        var finding = Assert.Single(ConformanceChecker.Check(document, Mtp11Profile.Instance));
        var model = MtpModelExtractor.Extract(document, Mtp11Profile.Instance).Value!;

        Assert.Contains(finding, model.Warnings);
    }
}
