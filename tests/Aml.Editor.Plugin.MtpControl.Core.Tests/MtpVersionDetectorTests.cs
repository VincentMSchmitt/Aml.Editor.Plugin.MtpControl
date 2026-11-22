using System;
using System.IO;
using System.Text;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Engine.CAEX;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// Every row of the detection table: declared (manifest entry only, exact whitelist), inferred from
/// the aspect structure when nothing is declared, and forced by the user. The paired TIA exports are
/// the real files the whitelist was measured on; the synthetic fixtures cover the rows no real file
/// exhibits, and the in-memory variants strip or rewrite a declaration on a real file so the
/// structure underneath stays genuine.
/// </summary>
public class MtpVersionDetectorTests
{
    private const string Manifest11Id = "VDI/VDE/NAMUR 2658-1:Manifest";
    private const string Manifest20Id = "ModuleTypePackage:Manifest.Base";

    // ---- Declared ---------------------------------------------------------------------------

    [Theory]
    [InlineData("TiaBohrmodul_Mtp11.aml")]
    [InlineData("DrillingModule.aml")]
    [InlineData("StampingModule.aml")]
    public void A_2658_1_manifest_1_1_0_declaration_is_MTP_1_1(string file)
    {
        var info = MtpVersionDetector.Detect(FixtureLoader.Load(file));

        Assert.Equal(Manifest11Id, info.DeclaredId);
        Assert.Equal("1.1.0", info.DeclaredVersion);
        Assert.Equal(MtpVersion.Mtp11, info.FileVersion);
        Assert.Equal(MtpVersion.Mtp11, info.InUse);
        Assert.Equal(VersionSource.Declared, info.Source);
        Assert.Null(info.RefusalReason);
    }

    [Fact]
    public void A_Manifest_Base_2_0_0_declaration_is_MTP_2_0()
    {
        var info = MtpVersionDetector.Detect(FixtureLoader.Load("TiaBohrmodul_Mtp20.aml"));

        Assert.Equal(Manifest20Id, info.DeclaredId);
        Assert.Equal("2.0.0", info.DeclaredVersion);
        Assert.Equal(MtpVersion.Mtp20, info.FileVersion);
        Assert.Equal(MtpVersion.Mtp20, info.InUse);
        Assert.Equal(VersionSource.Declared, info.Source);
        Assert.Null(info.RefusalReason);
    }

    /// <summary>
    /// The TIA 1.1 export also lists <c>ModuleTypePackage:ProcessValueSet.Base</c> 2.0.0. Only the
    /// manifest entry counts; a detector that matched any 2.0.0 entry would read this file as 2.0.
    /// The fact asserts the trap is still in the fixture, so the test cannot pass vacuously.
    /// </summary>
    [Fact]
    public void A_non_manifest_2_0_0_entry_beside_a_1_1_0_manifest_is_ignored()
    {
        Assert.Contains(
            "ModuleTypePackage:ProcessValueSet.Base",
            File.ReadAllText(FixtureLoader.Path("TiaBohrmodul_Mtp11.aml")),
            StringComparison.Ordinal);

        var info = MtpVersionDetector.Detect(FixtureLoader.Load("TiaBohrmodul_Mtp11.aml"));

        Assert.Equal(MtpVersion.Mtp11, info.FileVersion);
    }

    [Theory]
    [InlineData("Declared_1_2_0.aml", Manifest11Id, "1.2.0")]
    [InlineData("Declared_2_1_0.aml", Manifest20Id, "2.1.0")]
    public void A_declared_unsupported_version_is_refused_with_the_declaration_named(
        string file, string id, string version)
    {
        var info = MtpVersionDetector.Detect(FixtureLoader.Load(file));

        Assert.Equal(id, info.DeclaredId);
        Assert.Equal(version, info.DeclaredVersion);
        Assert.Null(info.FileVersion);
        Assert.Null(info.InUse);
        Assert.Equal(VersionSource.Declared, info.Source);
        Assert.True(info.IsRefused);
        Assert.Equal(
            $"This MTP declares {id} {version}. Supported: VDI/VDE/NAMUR 2658-1 Manifest 1.1.0 " +
            "(MTP 1.1) and ModuleTypePackage Manifest.Base 2.0.0 (MTP 2.0).",
            info.RefusalReason);
    }

    /// <summary>A supported version under an unknown identifier is still unknown.</summary>
    [Fact]
    public void An_unknown_manifest_identifier_is_refused()
    {
        var document = Mutate("Declared_2_1_0.aml", text => text.Replace(
            $"DocumentIdentifier=\"{Manifest20Id}\" Version=\"2.1.0\"",
            "DocumentIdentifier=\"ModuleTypePackage:Manifest.Extended\" Version=\"2.0.0\"",
            StringComparison.Ordinal));

        var info = MtpVersionDetector.Detect(document);

        Assert.Equal("ModuleTypePackage:Manifest.Extended", info.DeclaredId);
        Assert.True(info.IsRefused);
        Assert.False(info.CanForce);
        Assert.Contains("ModuleTypePackage:Manifest.Extended 2.0.0", info.RefusalReason, StringComparison.Ordinal);
    }

    /// <summary>
    /// Two manifest declarations that disagree name two versions at once; picking either would be a
    /// guess, so the file is refused like any other unsupported declaration.
    /// </summary>
    [Fact]
    public void Two_conflicting_manifest_declarations_are_refused()
    {
        var document = Mutate("TiaBohrmodul_Mtp20.aml", text => text.Replace(
            $"<Document Version=\"2.0.0\" DocumentIdentifier=\"{Manifest20Id}\" xmlns=\"\" />",
            $"<Document Version=\"2.0.0\" DocumentIdentifier=\"{Manifest20Id}\" xmlns=\"\" />" +
            $"<Document Version=\"1.1.0\" DocumentIdentifier=\"{Manifest11Id}\" xmlns=\"\" />",
            StringComparison.Ordinal));

        var info = MtpVersionDetector.Detect(document);

        Assert.True(info.IsRefused);
        Assert.False(info.CanForce);
        Assert.Equal(VersionSource.Declared, info.Source);
        Assert.Contains(Manifest11Id, info.RefusalReason, StringComparison.Ordinal);
        Assert.Contains(Manifest20Id, info.RefusalReason, StringComparison.Ordinal);
    }

    // ---- Inferred ---------------------------------------------------------------------------

    [Fact]
    public void An_undeclared_file_with_a_CommunicationSet_is_inferred_as_MTP_1_1()
    {
        var info = MtpVersionDetector.Detect(FixtureLoader.Load("Undeclared_Mtp11Structure.aml"));

        Assert.Null(info.DeclaredId);
        Assert.Null(info.DeclaredVersion);
        Assert.Equal(MtpVersion.Mtp11, info.FileVersion);
        Assert.Equal(MtpVersion.Mtp11, info.InUse);
        Assert.Equal(VersionSource.Inferred, info.Source);
        Assert.Null(info.RefusalReason);
    }

    [Fact]
    public void An_undeclared_file_with_DataAssemblySet_and_ServerAssemblySet_is_inferred_as_MTP_2_0()
    {
        var document = Mutate("TiaBohrmodul_Mtp20.aml", text => text.Replace(
            $"<Document Version=\"2.0.0\" DocumentIdentifier=\"{Manifest20Id}\" xmlns=\"\" />",
            string.Empty,
            StringComparison.Ordinal));

        var info = MtpVersionDetector.Detect(document);

        Assert.Null(info.DeclaredId);
        Assert.Equal(MtpVersion.Mtp20, info.FileVersion);
        Assert.Equal(MtpVersion.Mtp20, info.InUse);
        Assert.Equal(VersionSource.Inferred, info.Source);
    }

    [Fact]
    public void An_undeclared_file_with_both_structures_is_refused_but_forceable()
    {
        var info = MtpVersionDetector.Detect(FixtureLoader.Load("Undeclared_Ambiguous.aml"));

        Assert.Null(info.DeclaredId);
        Assert.Null(info.FileVersion);
        Assert.True(info.IsRefused);
        Assert.True(info.CanForce);
        Assert.Equal(VersionSource.Inferred, info.Source);
        Assert.Contains("both", info.RefusalReason, StringComparison.Ordinal);
    }

    [Fact]
    public void An_undeclared_file_with_neither_structure_is_refused_but_forceable()
    {
        var document = Mutate("Undeclared_Mtp11Structure.aml", text => text.Replace(
            "MTPSUCLib/CommunicationSet", "MTPSUCLib/SomethingElse", StringComparison.Ordinal));

        var info = MtpVersionDetector.Detect(document);

        Assert.True(info.IsRefused);
        Assert.True(info.CanForce);
        Assert.Contains("neither", info.RefusalReason, StringComparison.Ordinal);
    }

    /// <summary>Half of the 2.0 structure is not 2.0: both sets are required.</summary>
    [Fact]
    public void A_DataAssemblySet_without_a_ServerAssemblySet_is_not_inferred_as_MTP_2_0()
    {
        var document = Mutate("TiaBohrmodul_Mtp20.aml", text => text
            .Replace($"<Document Version=\"2.0.0\" DocumentIdentifier=\"{Manifest20Id}\" xmlns=\"\" />",
                string.Empty, StringComparison.Ordinal)
            .Replace("RefBaseSystemUnitPath=\"MTPServerAssemblySUCLib/ServerAssemblySet\"",
                "RefBaseSystemUnitPath=\"MTPServerAssemblySUCLib/SomethingElse\"", StringComparison.Ordinal));

        var info = MtpVersionDetector.Detect(document);

        Assert.True(info.IsRefused);
    }

    // ---- Forced -----------------------------------------------------------------------------

    [Fact]
    public void Forcing_a_declared_file_keeps_its_file_version_and_uses_the_forced_one()
    {
        var info = MtpVersionDetector.Detect(FixtureLoader.Load("TiaBohrmodul_Mtp20.aml"), MtpVersion.Mtp11);

        Assert.Equal(Manifest20Id, info.DeclaredId);
        Assert.Equal(MtpVersion.Mtp20, info.FileVersion);
        Assert.Equal(MtpVersion.Mtp11, info.InUse);
        Assert.Equal(VersionSource.Forced, info.Source);
        Assert.Null(info.RefusalReason);
    }

    [Fact]
    public void Forcing_an_inferred_file_keeps_its_file_version_and_uses_the_forced_one()
    {
        var info = MtpVersionDetector.Detect(FixtureLoader.Load("Undeclared_Mtp11Structure.aml"), MtpVersion.Mtp20);

        Assert.Equal(MtpVersion.Mtp11, info.FileVersion);
        Assert.Equal(MtpVersion.Mtp20, info.InUse);
        Assert.Equal(VersionSource.Forced, info.Source);
    }

    [Theory]
    [InlineData(MtpVersion.Mtp11)]
    [InlineData(MtpVersion.Mtp20)]
    public void Forcing_an_ambiguous_undeclared_file_uses_the_forced_version(MtpVersion forced)
    {
        var info = MtpVersionDetector.Detect(FixtureLoader.Load("Undeclared_Ambiguous.aml"), forced);

        Assert.Null(info.FileVersion);
        Assert.Equal(forced, info.InUse);
        Assert.Equal(VersionSource.Forced, info.Source);
        Assert.False(info.IsRefused);
        Assert.Null(info.RefusalReason);
    }

    [Theory]
    [InlineData("Declared_1_2_0.aml", MtpVersion.Mtp11)]
    [InlineData("Declared_2_1_0.aml", MtpVersion.Mtp20)]
    public void A_declared_unknown_version_can_never_be_forced(string file, MtpVersion forced)
    {
        var info = MtpVersionDetector.Detect(FixtureLoader.Load(file), forced);

        Assert.False(info.CanForce);
        Assert.True(info.IsRefused);
        Assert.Null(info.InUse);
        Assert.Equal(VersionSource.Declared, info.Source);
    }

    [Theory]
    [InlineData("TiaBohrmodul_Mtp11.aml")]
    [InlineData("TiaBohrmodul_Mtp20.aml")]
    [InlineData("Undeclared_Mtp11Structure.aml")]
    public void A_supported_file_can_be_forced(string file)
    {
        Assert.True(MtpVersionDetector.Detect(FixtureLoader.Load(file)).CanForce);
    }

    private static CAEXDocument Mutate(string file, Func<string, string> edit)
    {
        var original = File.ReadAllText(FixtureLoader.Path(file));
        var mutated = edit(original);
        Assert.NotEqual(original, mutated);

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(mutated));
        return CAEXDocument.LoadFromStream(stream);
    }
}
