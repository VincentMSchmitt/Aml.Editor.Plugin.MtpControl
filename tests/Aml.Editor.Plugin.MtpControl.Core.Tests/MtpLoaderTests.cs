using System.Linq;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Aml.Engine.CAEX;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// <see cref="MtpLoader"/> is the one entry point: detect → pick profile → extract. Refusals are ordinary
/// extraction failures that still carry the <see cref="MtpVersionInfo"/>, so the panel can show why.
/// </summary>
public class MtpLoaderTests
{
    [Theory]
    [InlineData("DrillingModule.aml")]
    [InlineData("StampingModule.aml")]
    public void A_declared_1_1_file_loads_exactly_as_the_1_1_profile_extracts_it(string file)
    {
        var loaded = MtpLoader.Load(FixtureLoader.Load(file));
        var direct = MtpModelExtractor.Extract(FixtureLoader.Load(file), Mtp11Profile.Instance).Value!;

        Assert.True(loaded.Extraction.IsOk, loaded.Extraction.Error);
        var model = loaded.Extraction.Value!;
        Assert.Equal(direct.ModuleName, model.ModuleName);
        Assert.Equal(direct.Services.Select(s => s.ElementId), model.Services.Select(s => s.ElementId));
        Assert.Equal(
            direct.Services.Sum(s => s.Nodes.Count + s.Procedures.Sum(p => p.Nodes.Count)),
            model.Services.Sum(s => s.Nodes.Count + s.Procedures.Sum(p => p.Nodes.Count)));
        Assert.Equal(direct.EndpointCandidates, model.EndpointCandidates);
        Assert.Equal(direct.Warnings, model.Warnings);
    }

    [Fact]
    public void The_model_carries_the_detected_version()
    {
        var loaded = MtpLoader.Load(FixtureLoader.DrillingModule());

        Assert.Equal(MtpVersion.Mtp11, loaded.Version.InUse);
        Assert.Equal(VersionSource.Declared, loaded.Version.Source);
        Assert.Same(loaded.Version, loaded.Extraction.Value!.Version);
    }

    [Fact]
    public void A_declared_unsupported_version_is_refused_with_the_detector_reason()
    {
        var loaded = MtpLoader.Load(FixtureLoader.Load("Declared_1_2_0.aml"));

        Assert.False(loaded.Extraction.IsOk);
        Assert.True(loaded.Version.IsRefused);
        Assert.Equal(loaded.Version.RefusalReason, loaded.Extraction.Error);
    }

    [Fact]
    public void Forcing_a_declared_unsupported_version_still_refuses()
    {
        var loaded = MtpLoader.Load(FixtureLoader.Load("Declared_2_1_0.aml"), MtpVersion.Mtp11);

        Assert.False(loaded.Extraction.IsOk);
        Assert.True(loaded.Version.IsRefused);
    }

    [Fact]
    public void A_document_that_is_not_an_MTP_is_refused()
    {
        var empty = CAEXDocument.New_CAEXDocument();

        var loaded = MtpLoader.Load(empty);

        Assert.False(loaded.Extraction.IsOk);
        Assert.True(loaded.Version.IsRefused);
        Assert.Contains("not an MTP", loaded.Extraction.Error);
    }

    [Fact]
    public void An_ambiguous_undeclared_file_is_refused_until_forced()
    {
        var auto = MtpLoader.Load(FixtureLoader.Load("Undeclared_Ambiguous.aml"));
        var forced = MtpLoader.Load(FixtureLoader.Load("Undeclared_Ambiguous.aml"), MtpVersion.Mtp11);

        Assert.False(auto.Extraction.IsOk);
        Assert.True(forced.Extraction.IsOk, forced.Extraction.Error);
        Assert.Equal(VersionSource.Forced, forced.Extraction.Value!.Version!.Source);
    }

    [Fact]
    public void Forcing_1_1_on_a_2_0_file_reads_it_with_the_1_1_profile()
    {
        var loaded = MtpLoader.Load(FixtureLoader.Load("TiaBohrmodul_Mtp20.aml"), MtpVersion.Mtp11);

        Assert.True(loaded.Extraction.IsOk, loaded.Extraction.Error);
        Assert.Equal(MtpVersion.Mtp20, loaded.Version.FileVersion);
        Assert.Equal(MtpVersion.Mtp11, loaded.Version.InUse);
        Assert.Equal(VersionSource.Forced, loaded.Extraction.Value!.Version!.Source);
    }

    [Fact]
    public void A_2_0_file_is_read_with_the_2_0_profile()
    {
        var loaded = MtpLoader.Load(FixtureLoader.Load("TiaBohrmodul_Mtp20.aml"));

        Assert.Equal(MtpVersion.Mtp20, loaded.Version.InUse);
        Assert.True(loaded.Extraction.IsOk, loaded.Extraction.Error);

        var model = loaded.Extraction.Value!;
        Assert.Equal(MtpVersion.Mtp20, model.Version!.InUse);
        Assert.Equal(42, Assert.Single(model.Services).Nodes.Count);
        Assert.Equal("opc.tcp://192.168.0.1:4840", Assert.Single(model.EndpointCandidates).Url);
    }

    [Fact]
    public void Forcing_2_0_on_a_1_1_file_reads_it_with_the_2_0_profile()
    {
        var loaded = MtpLoader.Load(FixtureLoader.DrillingModule(), MtpVersion.Mtp20);

        Assert.True(loaded.Extraction.IsOk, loaded.Extraction.Error);
        Assert.Equal(MtpVersion.Mtp11, loaded.Version.FileVersion);
        Assert.Equal(MtpVersion.Mtp20, loaded.Version.InUse);

        // The 2.0 profile finds none of a 1.1 file's DataAssemblies or servers — and says so.
        var model = loaded.Extraction.Value!;
        Assert.All(model.Services, s => Assert.Empty(s.Nodes));
        Assert.Empty(model.EndpointCandidates);
        Assert.Contains(model.Warnings, w => w.StartsWith("MTP V2.0.0", StringComparison.Ordinal));
    }
}
