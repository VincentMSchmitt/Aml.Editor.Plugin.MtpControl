using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>What <see cref="MtpLoader.Load"/> produced.</summary>
/// <param name="Version">
/// What version detection decided. Present on success and on failure alike, so a refused file can still say
/// what it declared and why it was refused.
/// </param>
/// <param name="Extraction">
/// The extracted model, or the failure. A refusal is an ordinary failure whose error is
/// <see cref="MtpVersionInfo.RefusalReason"/>.
/// </param>
public sealed record MtpLoadResult(MtpVersionInfo Version, ExtractionResult<PeaModel> Extraction);

/// <summary>
/// The one entry point for reading an MTP: detect the version, pick its profile, extract with it.
/// </summary>
public static class MtpLoader
{
    /// <summary>Reads a document as the MTP version it is, or as the version the user forces.</summary>
    /// <param name="document">The document to read.</param>
    /// <param name="forced">
    /// The version to read it as, or null for automatic detection. Has no effect on a file that declares an
    /// unsupported version — see <see cref="MtpVersionInfo.CanForce"/>.
    /// </param>
    /// <returns>The version decision and the extraction. Never throws for an unreadable file.</returns>
    public static MtpLoadResult Load(CAEXDocument document, MtpVersion? forced = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        var version = MtpVersionDetector.Detect(document, forced);

        if (version.InUse is not { } inUse)
        {
            return new MtpLoadResult(version, ExtractionResult<PeaModel>.Fail(version.RefusalReason!));
        }

        if (ProfileFor(inUse) is not { } profile)
        {
            return new MtpLoadResult(version, ExtractionResult<PeaModel>.Fail(
                "This file is MTP 2.0. Reading MTP 2.0 files is not implemented yet."));
        }

        var extraction = MtpModelExtractor.Extract(document, profile);

        return new MtpLoadResult(version, extraction.IsOk
            ? ExtractionResult<PeaModel>.Ok(extraction.Value! with { Version = version })
            : extraction);
    }

    /// <summary>The profile that reads <paramref name="version"/>; null until <c>Mtp20Profile</c> exists (MTP-CTL-04).</summary>
    private static MtpProfile? ProfileFor(MtpVersion version) => version switch
    {
        MtpVersion.Mtp11 => Mtp11Profile.Instance,
        _ => null,
    };
}
