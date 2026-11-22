using System;
using System.IO;
using System.Text;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// FIX 2: spec §7.2 binds <c>WQC</c> on <c>ServiceControl</c> and on each
/// <c>ProcedureHealthView</c>. The join is the same RefID-value convention used for
/// ServiceControl/Service (spec §3.4 step 7), one level down: a ProcedureHealthView's
/// <c>RefID</c> equals its Procedure's own <c>RefID</c>.
/// </summary>
public class ProcedureHealthViewTests
{
    [Fact]
    public void Every_procedure_in_DrillingModule_resolves_its_WQC_node()
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);

        var procedures = result.Value!.Services.SelectMany(s => s.Procedures).ToList();
        Assert.Equal(7, procedures.Count);

        Assert.All(procedures, procedure =>
            Assert.True(procedure.Nodes.ContainsKey("WQC"), $"{procedure.Name} has no WQC node"));
    }

    [Fact]
    public void StampingModules_single_procedure_resolves_its_WQC_node()
    {
        var result = MtpModelExtractor.Extract(FixtureLoader.StampingModule(), Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);

        var procedure = Assert.Single(result.Value!.Services.Single().Procedures);
        Assert.True(procedure.Nodes.ContainsKey("WQC"));
    }

    /// <summary>
    /// A procedure with no matching ProcedureHealthView must degrade to an empty dictionary, not
    /// throw. Synthesised from StampingModule by breaking the RefID join: the ProcedureHealthView's
    /// own RefID (first occurrence of the shared GUID in the file) is replaced with one that
    /// matches nothing, while the Procedure's RefID is left untouched.
    /// </summary>
    [Fact]
    public void A_procedure_with_no_matching_health_view_gets_an_empty_dictionary()
    {
        const string sharedRefId = "aca7cbcb-9055-42c5-85f7-349056034eb5";
        const string unmatchedRefId = "99999999-9999-9999-9999-999999999999";

        var text = File.ReadAllText(FixtureLoader.Path("StampingModule.aml"));
        var firstOccurrence = text.IndexOf(sharedRefId, StringComparison.Ordinal);
        Assert.True(firstOccurrence >= 0, "fixture no longer contains the expected shared RefID");

        var mutated = string.Concat(
            text.AsSpan(0, firstOccurrence),
            unmatchedRefId,
            text.AsSpan(firstOccurrence + sharedRefId.Length));

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(mutated));
        var document = CAEXDocument.LoadFromStream(stream);

        var result = MtpModelExtractor.Extract(document, Mtp11Profile.Instance);
        Assert.True(result.IsOk, result.Error);

        var procedure = Assert.Single(result.Value!.Services.Single().Procedures);
        Assert.Empty(procedure.Nodes);
    }
}
