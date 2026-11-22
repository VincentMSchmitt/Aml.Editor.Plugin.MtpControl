using System.Xml.Linq;
using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// Decides which MTP version a document is before anything is extracted from it.
///
/// Three paths, in order:
/// <list type="number">
/// <item><b>Declared</b> — the manifest entry in <c>CAEXFile/AdditionalInformation/Document</c>, checked
/// against an exact whitelist. Only the manifest entry counts: the TIA 1.1 export also lists
/// <c>ModuleTypePackage:ProcessValueSet.Base</c> 2.0.0. Library versions, <c>SchemaVersion</c> and the
/// container are not signals.</item>
/// <item><b>Inferred</b> — when nothing is declared, from the aspect sets directly under
/// <c>ModuleTypePackage</c>.</item>
/// <item><b>Forced</b> — the user's override, applied on top of either, except on a file that declares a
/// version outside the whitelist.</item>
/// </list>
/// The whitelist is exact rather than "same major version": the 2.0 specification promises minor-version
/// compatibility only under conditions, and this plugin operates real equipment, so a version is supported
/// once it has been measured on a real file.
/// </summary>
public static class MtpVersionDetector
{
    private const string Manifest11Id = "VDI/VDE/NAMUR 2658-1:Manifest";
    private const string Manifest11Version = "1.1.0";
    private const string Manifest20Id = "ModuleTypePackage:Manifest.Base";
    private const string Manifest20Version = "2.0.0";

    private const string ModuleTypePackageSuc = "MTPSUCLib/ModuleTypePackage";
    private const string CommunicationSetSuc = "MTPSUCLib/CommunicationSet";
    private const string DataAssemblySetSuc = "MTPDataAssemblySUCLib/DataAssemblySet";
    private const string ServerAssemblySetSuc = "MTPServerAssemblySUCLib/ServerAssemblySet";

    private const string SupportedSentence =
        "Supported: VDI/VDE/NAMUR 2658-1 Manifest 1.1.0 (MTP 1.1) and ModuleTypePackage Manifest.Base 2.0.0 (MTP 2.0).";

    private const string Structure11 = "MTP 1.1 (CommunicationSet)";
    private const string Structure20 = "MTP 2.0 (DataAssemblySet and ServerAssemblySet)";

    /// <summary>Detects the document's MTP version.</summary>
    /// <param name="document">The document to inspect.</param>
    /// <param name="forced">
    /// The version the user forces, or null for automatic detection. Ignored on a file that declares an
    /// unsupported version or identifier — see <see cref="MtpVersionInfo.CanForce"/>.
    /// </param>
    /// <returns>What was detected and which version is in use. Never throws for an unrecognisable file.</returns>
    public static MtpVersionInfo Detect(CAEXDocument document, MtpVersion? forced = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        var detected = DetectFromFile(document);

        if (forced is null || !detected.CanForce) return detected;

        return detected with { InUse = forced, Source = VersionSource.Forced, RefusalReason = null };
    }

    private static MtpVersionInfo DetectFromFile(CAEXDocument document)
    {
        var manifests = ManifestDeclarations(document);

        return manifests.Count switch
        {
            0 => Infer(document),
            1 => FromDeclaration(manifests[0].Id, manifests[0].Version),
            _ => new MtpVersionInfo(null, null, null, null, VersionSource.Declared,
                "This MTP declares more than one manifest: " +
                string.Join(", ", manifests.Select(m => $"{m.Id} {m.Version}")) + ". " + SupportedSentence),
        };
    }

    private static MtpVersionInfo FromDeclaration(string id, string version)
    {
        MtpVersion? fileVersion = (id, version) switch
        {
            (Manifest11Id, Manifest11Version) => MtpVersion.Mtp11,
            (Manifest20Id, Manifest20Version) => MtpVersion.Mtp20,
            _ => null,
        };

        return fileVersion is null
            ? new MtpVersionInfo(id, version, null, null, VersionSource.Declared,
                $"This MTP declares {id} {version}. {SupportedSentence}")
            : new MtpVersionInfo(id, version, fileVersion, fileVersion, VersionSource.Declared, null);
    }

    private static MtpVersionInfo Infer(CAEXDocument document)
    {
        var moduleTypePackage = document.CAEXFile.InstanceHierarchy
            .SelectMany(h => h.Descendants<InternalElementType>())
            .FirstOrDefault(e => e.RefBaseSystemUnitPath == ModuleTypePackageSuc);

        if (moduleTypePackage is null)
        {
            return Refused("This document declares no manifest version and contains no ModuleTypePackage " +
                "element — it is not an MTP.");
        }

        var sets = moduleTypePackage.InternalElement
            .Select(e => e.RefBaseSystemUnitPath)
            .ToHashSet(StringComparer.Ordinal);

        var looks11 = sets.Contains(CommunicationSetSuc);
        var looks20 = sets.Contains(DataAssemblySetSuc) && sets.Contains(ServerAssemblySetSuc);

        return (looks11, looks20) switch
        {
            (true, false) => new MtpVersionInfo(null, null, MtpVersion.Mtp11, MtpVersion.Mtp11, VersionSource.Inferred, null),
            (false, true) => new MtpVersionInfo(null, null, MtpVersion.Mtp20, MtpVersion.Mtp20, VersionSource.Inferred, null),
            (true, true) => Refused(
                $"This MTP declares no manifest version, and its structure matches both {Structure11} and " +
                $"{Structure20}. Choose the version to read it as."),
            _ => Refused(
                $"This MTP declares no manifest version, and its structure matches neither {Structure11} nor " +
                $"{Structure20}. Choose the version to read it as."),
        };

        static MtpVersionInfo Refused(string reason) =>
            new(null, null, null, null, VersionSource.Inferred, reason);
    }

    /// <summary>
    /// The distinct manifest declarations in the CAEX header. Matched on local names: the TIA exports put
    /// <c>Document</c> in no namespace (<c>xmlns=""</c>), other writers leave it in the CAEX namespace. An
    /// entry is a manifest when the part after the identifier's last colon starts with <c>Manifest</c> —
    /// so an unknown manifest identifier is still recognised, and refused, rather than silently skipped.
    /// </summary>
    private static List<(string Id, string Version)> ManifestDeclarations(CAEXDocument document) =>
        document.CAEXFile.Node
            .Elements().Where(e => e.Name.LocalName == "AdditionalInformation")
            .Elements().Where(e => e.Name.LocalName == "Document")
            .Select(d => (Id: Value(d, "DocumentIdentifier"), Version: Value(d, "Version")))
            .Where(d => IsManifest(d.Id))
            .Distinct()
            .ToList();

    private static string Value(XElement element, string attribute) =>
        element.Attribute(attribute)?.Value.Trim() ?? string.Empty;

    private static bool IsManifest(string documentIdentifier)
    {
        var colon = documentIdentifier.LastIndexOf(':');
        return colon >= 0 &&
            documentIdentifier.AsSpan(colon + 1).StartsWith("Manifest", StringComparison.Ordinal);
    }
}
