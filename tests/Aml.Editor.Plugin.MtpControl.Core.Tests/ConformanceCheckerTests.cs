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

    /// <summary>
    /// A service set whose reference leads nowhere yields no services, so the file must say why. Otherwise the
    /// panel is empty without a reason.
    /// </summary>
    [Theory]
    [InlineData("00000000-0000-4000-8000-0000000dead0", "'00000000-0000-4000-8000-0000000dead0'")]
    [InlineData("", "without an AspectRef value")]
    public void A_service_set_that_points_to_no_hierarchy_is_reported(string aspectRef, string expected)
    {
        const string declared = "<Value>5c13bddc-afb9-45c1-91ae-70a29a7eefc5</Value>";
        var text = File.ReadAllText(FixtureLoader.Path("StampingModule.aml"));
        Assert.Contains(declared, text, StringComparison.Ordinal);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(
            text.Replace(declared, $"<Value>{aspectRef}</Value>", StringComparison.Ordinal)));

        var model = MtpModelExtractor.Extract(CAEXDocument.LoadFromStream(stream), Mtp11Profile.Instance).Value!;

        Assert.Empty(model.Services);
        var finding = Assert.Single(model.Warnings);
        Assert.StartsWith("VDI/VDE/NAMUR 2658 Blatt 1 §8.3", finding, StringComparison.Ordinal);
        Assert.Contains(expected, finding, StringComparison.Ordinal);
        Assert.Contains("no services can be resolved", finding, StringComparison.Ordinal);
    }
}
