using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests;

/// <summary>
/// What the footer flair shows for each version decision — label, tone, tooltip and menu state — projected from
/// real detector output on the version fixtures, so the flair can never disagree with what was detected.
/// Five visible states (declared, inferred, forced, refused-forceable, refused) plus hidden.
/// </summary>
public class MtpVersionFlairProjectionTests
{
    private static MtpVersionFlair Project(string fixture, MtpVersion? forced = null, bool connected = false) =>
        MtpVersionFlairProjection.Project(
            MtpVersionDetector.Detect(FixtureLoader.Load(fixture), forced), isMtp: true, isConnected: connected);

    [Fact]
    public void Declared_is_green_with_the_full_declaration_in_the_tooltip()
    {
        var flair = Project("TiaBohrmodul_Mtp20.aml");

        Assert.True(flair.IsVisible);
        Assert.Equal("MTP 2.0", flair.Label);
        Assert.Equal(MtpVersionFlairTone.Supported, flair.Tone);
        Assert.Contains("ModuleTypePackage:Manifest.Base 2.0.0", flair.ToolTip, StringComparison.Ordinal);
        Assert.True(flair.HasMenu);
        Assert.True(flair.IsMenuEnabled);
        Assert.Equal("Auto (detected: 2.0)", flair.AutoItemLabel);
        Assert.Null(flair.ForcedVersion);
    }

    [Fact]
    public void Inferred_is_yellow_and_says_why()
    {
        var flair = Project("Undeclared_Mtp11Structure.aml");

        Assert.Equal("MTP 1.1 (inferred)", flair.Label);
        Assert.Equal(MtpVersionFlairTone.Caution, flair.Tone);
        Assert.Contains("No manifest version", flair.ToolTip, StringComparison.Ordinal);
        Assert.Contains("CommunicationSet", flair.ToolTip, StringComparison.Ordinal);
        Assert.Equal("Auto (detected: 1.1)", flair.AutoItemLabel);
        Assert.True(flair.IsMenuEnabled);
    }

    [Fact]
    public void Forced_is_yellow_and_names_both_the_file_and_the_version_in_use()
    {
        var flair = Project("TiaBohrmodul_Mtp20.aml", forced: MtpVersion.Mtp11);

        Assert.Equal("File 2.0 · Using 1.1 (forced)", flair.Label);
        Assert.Equal(MtpVersionFlairTone.Caution, flair.Tone);
        Assert.Contains("ModuleTypePackage:Manifest.Base 2.0.0", flair.ToolTip, StringComparison.Ordinal);
        Assert.Equal(MtpVersion.Mtp11, flair.ForcedVersion);
        Assert.Equal("Auto (detected: 2.0)", flair.AutoItemLabel);
        Assert.True(flair.IsMenuEnabled);
    }

    [Fact]
    public void Forcing_the_detected_version_reads_as_forced_without_a_File_part()
    {
        var flair = Project("TiaBohrmodul_Mtp20.aml", forced: MtpVersion.Mtp20);

        Assert.Equal("MTP 2.0 (forced)", flair.Label);
        Assert.Equal(MtpVersionFlairTone.Caution, flair.Tone);
    }

    [Fact]
    public void Forcing_an_ambiguous_file_names_only_the_version_in_use()
    {
        var flair = Project("Undeclared_Ambiguous.aml", forced: MtpVersion.Mtp20);

        Assert.Equal("Using 2.0 (forced)", flair.Label);
        Assert.Equal(MtpVersionFlairTone.Caution, flair.Tone);
        Assert.Equal("Auto (not detected)", flair.AutoItemLabel);
    }

    [Fact]
    public void An_undeclared_ambiguous_file_is_red_but_keeps_its_menu()
    {
        var flair = Project("Undeclared_Ambiguous.aml");

        Assert.Equal("MTP version unknown", flair.Label);
        Assert.Equal(MtpVersionFlairTone.Refused, flair.Tone);
        Assert.Contains("Choose the version", flair.ToolTip, StringComparison.Ordinal);
        Assert.True(flair.HasMenu);
        Assert.True(flair.IsMenuEnabled);
        Assert.Equal("Auto (not detected)", flair.AutoItemLabel);
    }

    [Theory]
    [InlineData("Declared_1_2_0.aml", "MTP 1.2 · not supported", "1.2.0")]
    [InlineData("Declared_2_1_0.aml", "MTP 2.1 · not supported", "ModuleTypePackage:Manifest.Base 2.1.0")]
    public void A_declared_unsupported_version_is_red_with_no_menu(string fixture, string label, string declared)
    {
        var flair = Project(fixture);

        Assert.Equal(label, flair.Label);
        Assert.Equal(MtpVersionFlairTone.Refused, flair.Tone);
        Assert.Contains(declared, flair.ToolTip, StringComparison.Ordinal);
        Assert.Contains("Supported:", flair.ToolTip, StringComparison.Ordinal); // the refusal reason
        Assert.False(flair.HasMenu);
        Assert.False(flair.IsMenuEnabled);
    }

    [Theory]
    [InlineData("TiaBohrmodul_Mtp20.aml")]
    [InlineData("Undeclared_Ambiguous.aml")]
    public void While_connected_the_menu_shows_but_is_disabled_and_the_tooltip_says_why(string fixture)
    {
        var flair = Project(fixture, connected: true);

        Assert.True(flair.HasMenu);
        Assert.False(flair.IsMenuEnabled);
        Assert.Contains("Disconnect", flair.ToolTip, StringComparison.Ordinal);
    }

    [Fact]
    public void Nothing_loaded_or_not_an_MTP_hides_the_flair()
    {
        Assert.False(MtpVersionFlairProjection.Project(null, isMtp: false, isConnected: false).IsVisible);

        var notAnMtp = MtpVersionDetector.Detect(Aml.Engine.CAEX.CAEXDocument.New_CAEXDocument());
        Assert.False(MtpVersionFlairProjection.Project(notAnMtp, isMtp: false, isConnected: false).IsVisible);
    }
}
