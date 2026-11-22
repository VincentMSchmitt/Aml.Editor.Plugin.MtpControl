namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// The MTP versions the plugin can read. VDI/VDE/NAMUR 2658 files are called MTP 1.1 throughout —
/// no file in the sample set declares a "1.0", and Blatt 1 defines manifest version 1.1.0 only.
/// </summary>
public enum MtpVersion
{
    /// <summary>VDI/VDE/NAMUR 2658, manifest <c>VDI/VDE/NAMUR 2658-1:Manifest</c> 1.1.0.</summary>
    Mtp11,

    /// <summary>The NAMUR/ZVEI/PI specification of November 2025, manifest <c>ModuleTypePackage:Manifest.Base</c> 2.0.0.</summary>
    Mtp20,
}

/// <summary>How the version in use was decided.</summary>
public enum VersionSource
{
    /// <summary>From the manifest entry in the CAEX header's <c>AdditionalInformation</c>.</summary>
    Declared,

    /// <summary>From the aspect structure under <c>ModuleTypePackage</c>, because nothing was declared.</summary>
    Inferred,

    /// <summary>Chosen by the user, overriding what was declared or inferred.</summary>
    Forced,
}

/// <summary>
/// What version detection found, and which reading algorithm runs as a result.
/// </summary>
/// <param name="DeclaredId">
/// The manifest entry's <c>DocumentIdentifier</c>, e.g. <c>ModuleTypePackage:Manifest.Base</c>, or null when the
/// file declares none.
/// </param>
/// <param name="DeclaredVersion">The manifest entry's <c>Version</c>, e.g. <c>2.0.0</c>, or null when the file declares none.</param>
/// <param name="FileVersion">What the file is, or null when its version is unsupported or unrecognisable.</param>
/// <param name="InUse">Which version's algorithm runs, or null when the file is refused.</param>
/// <param name="Source">How <paramref name="InUse"/> was decided — or, for a refusal, which path refused it.</param>
/// <param name="RefusalReason">Why the file is refused, worded for display; null when it is not.</param>
public sealed record MtpVersionInfo(
    string? DeclaredId,
    string? DeclaredVersion,
    MtpVersion? FileVersion,
    MtpVersion? InUse,
    VersionSource Source,
    string? RefusalReason)
{
    /// <summary>Whether the file is refused: no algorithm runs on it.</summary>
    public bool IsRefused => InUse is null;

    /// <summary>
    /// Whether the user may override the version. A file that declares a version or identifier outside the
    /// whitelist can never be forced: it says what it is, and that is not something the plugin has measured.
    /// </summary>
    public bool CanForce => Source != VersionSource.Declared || FileVersion is not null;
}
