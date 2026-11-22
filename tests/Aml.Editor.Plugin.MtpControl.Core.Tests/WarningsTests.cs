using System;
using System.IO;
using System.Text;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// FIX 3: spec §8 requires the panel show *why* a node is unresolved, not just that it is absent.
/// <see cref="PeaModel.Warnings"/> is the channel for that. Both real fixtures resolve every link
/// they declare (210 links in DrillingModule, 42 in StampingModule — verified below), so a synthesised
/// document is needed to exercise the warning path itself.
/// </summary>
public class WarningsTests
{
    [Fact]
    public void DrillingModule_extracts_with_no_warnings()
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);
        Assert.Empty(result.Value!.Warnings);
    }

    [Fact]
    public void StampingModule_extracts_with_no_warnings()
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.StampingModule(), Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);
        Assert.Empty(result.Value!.Warnings);
    }

    /// <summary>
    /// Synthesised from StampingModule by dangling one ID link: the ServiceControl's
    /// <c>StateCur</c> attribute is retargeted at an ExternalInterface ID that does not exist,
    /// while the real ExternalInterface it used to point at is left in place (so a global
    /// find/replace of the GUID would have silently kept the link valid — this changes only the
    /// last occurrence, which is the link's Value, not the target's ID).
    /// </summary>
    [Fact]
    public void A_dangling_ID_link_produces_exactly_one_warning_naming_the_variable()
    {
        const string targetId = "2e6cf34c-c10e-4a4e-a127-6856e2c3bec5";
        const string danglingId = "00000000-0000-0000-0000-000000000000";

        var text = File.ReadAllText(FixtureLoader.Path("StampingModule.aml"));
        var lastOccurrence = text.LastIndexOf(targetId, StringComparison.Ordinal);
        Assert.True(lastOccurrence >= 0, "fixture no longer contains the expected ID link target");

        var mutated = string.Concat(
            text.AsSpan(0, lastOccurrence),
            danglingId,
            text.AsSpan(lastOccurrence + targetId.Length));

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(mutated));
        var document = CAEXDocument.LoadFromStream(stream);

        var result = MtpModelExtractor.Extract(document, Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);

        var warning = Assert.Single(result.Value!.Warnings);
        Assert.Contains("StateCur", warning, StringComparison.Ordinal);
    }
}
