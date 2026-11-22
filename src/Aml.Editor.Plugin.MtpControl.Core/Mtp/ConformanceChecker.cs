using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// Detects MTP constructs that deviate from VDI/VDE/NAMUR 2658, so a user whose file is out of
/// spec gets an explanation instead of a silently empty panel.
///
/// The extractor deliberately does NOT read these constructs (spec §3.5) — accepting them would
/// mean implementing things the standard does not define, and would contradict the sibling
/// MtpVerification plugin, whose purpose is flagging exactly these violations.
///
/// Every check scans the document independently of the extraction chain, because the most severe
/// deviation breaks that chain at its first hop.
///
/// One deviation is the exception: an <c>Identifier</c> with no derived node-ID type is still read, its kind
/// taken from <c>AttributeDataType</c> by <see cref="NodeKindResolver"/>. That fallback is warned here, once
/// per file, so it is never silent.
///
/// The class paths and the cited standard come from the <see cref="MtpProfile"/>. The rules themselves are
/// the VDI/VDE/NAMUR 2658 (MTP 1.1) ones; MTP 2.0 rules arrive with <c>Mtp20Profile</c>.
/// </summary>
public static class ConformanceChecker
{
    private const string ServiceSetSuc = MtpProfile.ServiceSetSuc;
    private const string AspectSetReferenceClass = MtpProfile.AspectSetReferenceClass;
    private const string IdLinkAttributeType = MtpProfile.IdLinkAttributeType;

    /// <summary>Checks a document against the MTP structure this plugin relies on.</summary>
    /// <param name="document">The document to inspect.</param>
    /// <param name="profile">The version profile whose class paths and standard apply.</param>
    /// <returns>One message per deviation found; empty when the document is conformant.</returns>
    public static IReadOnlyList<string> Check(CAEXDocument document, MtpProfile profile)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(profile);

        var citation = profile.CitedStandard;

        var elements = document.CAEXFile.InstanceHierarchy
            .SelectMany(h => h.Descendants<InternalElementType>())
            .ToList();

        var findings = new List<string>();

        CheckAspectReference(elements, citation, findings);
        CheckProcedureClass(elements, citation, findings);
        CheckServiceControlClass(elements, profile, findings);
        CheckUntypedLinks(elements, profile, findings);
        CheckNodeIdTypes(elements, profile, findings);

        return findings;
    }

    /// <summary>Deviation 1 — Blatt 1 §8.3 requires an AspectSetReference carrying AspectRef.</summary>
    private static void CheckAspectReference(
        IReadOnlyList<InternalElementType> elements, string citation, List<string> findings)
    {
        var serviceSet = elements.FirstOrDefault(e => e.RefBaseSystemUnitPath == ServiceSetSuc);
        if (serviceSet is null) return;

        var hasAspectReference = serviceSet.ExternalInterface
            .Any(i => i.RefBaseClassPath == AspectSetReferenceClass);

        if (hasAspectReference) return;

        var refUri = serviceSet.ExternalInterface
            .Select(i => i.Attribute["refURI"]?.Value)
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

        var found = refUri is null
            ? "no aspect reference at all"
            : $"an ExternalDataConnector with refURI '{refUri}', which names the hierarchy instead of "
              + "identifying it, and which the standard defines only for attachment references";

        findings.Add(
            $"{citation} Blatt 1 §8.3: the ServiceSet must carry an {AspectSetReferenceClass} whose "
            + $"AspectRef attribute holds the service hierarchy's ID. This MTP has {found}. "
            + "Consequently no services can be resolved and the panel will be empty.");
    }

    /// <summary>Deviation 2 — Blatt 4 Table 30 fixes the Procedure class path.</summary>
    private static void CheckProcedureClass(
        IReadOnlyList<InternalElementType> elements, string citation, List<string> findings)
    {
        foreach (var wrong in new[] { "MTPServiceSUCLib/Procedure", "MTPServiceSUCLib/ServiceProcedure" })
        {
            var count = elements.Count(e => e.RefBaseSystemUnitPath == wrong);
            if (count == 0) continue;

            findings.Add(
                $"{citation} Blatt 4 Table 30: procedures must use the system-unit class "
                + $"'{MtpProfile.ProcedureSuc}'. This MTP declares {count} procedure(s) as "
                + $"'{wrong}', so none of them are read and procedure selection is unavailable.");
        }
    }

    /// <summary>Deviation 3 — Blatt 4 places ServiceControl under ServiceElement.</summary>
    private static void CheckServiceControlClass(
        IReadOnlyList<InternalElementType> elements, MtpProfile profile, List<string> findings)
    {
        const string wrong = "MTPDataObjectSUCLib/DataAssembly/ServiceControl";

        var count = elements.Count(e => e.RefBaseSystemUnitPath == wrong);
        if (count == 0) return;

        findings.Add(
            $"{profile.CitedStandard} Blatt 4 §8.2.2 Table 13: the service control interface must use "
            + $"'{profile.ServiceControlSuc}'. This MTP declares "
            + $"{count} of them as '{wrong}', so no service's variables can be resolved.");
    }

    /// <summary>
    /// Deviation 4 — Blatt 1 Table 7 requires an ID link to be marked with IDLinkAttributeType.
    /// Detected by finding attributes that carry a resolvable OPCUAItem GUID but no
    /// RefAttributeType at all; the extractor cannot infer intent from a bare value.
    /// </summary>
    private static void CheckUntypedLinks(
        IReadOnlyList<InternalElementType> elements, MtpProfile profile, List<string> findings)
    {
        var itemIds = elements
            .SelectMany(e => e.ExternalInterface)
            .Where(i => i.RefBaseClassPath == profile.OpcUaItemClass)
            .Select(i => i.ID)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (itemIds.Count == 0) return;

        var untyped = elements
            .SelectMany(e => e.Attribute)
            .Count(a => a.RefAttributeType is null
                        && !string.IsNullOrWhiteSpace(a.Value)
                        && itemIds.Contains(a.Value.Trim()));

        if (untyped == 0) return;

        findings.Add(
            $"{profile.CitedStandard} Blatt 1 Table 7: an ID link must set its RefAttributeType to "
            + $"'MTPATLib/IDReferenceType/{IdLinkAttributeType}'. This MTP has {untyped} attribute(s) "
            + "holding an OPC UA item reference with no RefAttributeType, so they cannot be "
            + "distinguished from static values and are not read as node references.");
    }

    /// <summary>
    /// Deviation 5 — Blatt 5.1 Table 33: an item's <c>Identifier</c> declares its node-ID kind through an
    /// attribute type derived from <c>OPCUABaseNodeIDType</c>. Items with no type, or only the base type, are
    /// still read through <see cref="NodeKindResolver"/>'s <c>AttributeDataType</c> fallback; this reports that
    /// once for the whole file, and says how many could not be typed even that way.
    /// </summary>
    private static void CheckNodeIdTypes(
        IReadOnlyList<InternalElementType> elements, MtpProfile profile, List<string> findings)
    {
        var fallbacks = elements
            .SelectMany(e => e.ExternalInterface)
            .Where(i => i.RefBaseClassPath == profile.OpcUaItemClass)
            .Select(i => i.Attribute["Identifier"])
            .Where(identifier => identifier is not null)
            .Select(NodeKindResolver.Resolve)
            .Where(resolution => resolution.FromAttributeDataType)
            .ToList();

        if (fallbacks.Count == 0) return;

        var untyped = fallbacks.Count(resolution => resolution.Kind == NodeIdKind.Unknown);
        var consequence = untyped == 0
            ? "their kind was taken from AttributeDataType instead (xs:string = String, xs:ID = Guid, "
              + "xs:base64Binary = Opaque, integer types = Numeric)"
            : $"their kind was taken from AttributeDataType instead, but {untyped} of them carry a data type "
              + "that maps to no node-ID kind and cannot be bound";

        findings.Add(
            $"{profile.CitedStandard} Blatt 5.1 Table 33: an OPC UA item's Identifier must declare its node-ID "
            + $"kind through an attribute type derived from '{NodeKindResolver.BaseNodeIdType}'. This MTP has "
            + $"{fallbacks.Count} Identifier(s) with no type or only the base type, so {consequence}.");
    }
}
