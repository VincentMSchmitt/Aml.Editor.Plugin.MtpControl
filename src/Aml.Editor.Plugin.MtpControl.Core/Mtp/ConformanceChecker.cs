using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// Detects MTP constructs that deviate from the standard of the version being read — VDI/VDE/NAMUR 2658 for
/// MTP 1.1, the V2.0.0 specification series for MTP 2.0 — so a user whose file is out of spec gets an
/// explanation instead of a silently empty panel.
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
/// The class paths and the cited standard come from the <see cref="MtpProfile"/>; which rule set runs is the
/// profile's <see cref="MtpProfile.Version"/>. Each rule cites the clause it enforces — Blatt and table for
/// VDI 2658, part and section of the V2.0.0 release (November 2025) for MTP 2.0 — checked against those texts.
/// </summary>
public static class ConformanceChecker
{
    private const string ServiceSetSuc = MtpProfile.ServiceSetSuc;
    private const string AspectSetReferenceClass = MtpProfile.AspectSetReferenceClass;
    private const string IdLinkAttributeType = MtpProfile.IdLinkAttributeType;

    /// <summary>
    /// What a finding says when its fault costs the file all its services. <see cref="PeaModel.NoServicesReason"/>
    /// finds such a finding by it, because findings have no reason code yet.
    /// </summary>
    internal const string NoServicesConsequence = "no services can be resolved and the panel will be empty";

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

        switch (profile.Version)
        {
            case MtpVersion.Mtp11:
                CheckAspectReference(document, elements, citation, findings);
                CheckProcedureClass(elements, $"{citation} Blatt 4 Table 30", findings);
                CheckServiceControlClass(elements, profile, findings);
                CheckUntypedLinks(elements, profile, $"{citation} Blatt 1 Table 7", findings);
                CheckNodeIdTypes(elements, profile, $"{citation} Blatt 5.1 Table 33", findings);
                break;

            case MtpVersion.Mtp20:
                CheckAspectSets20(document, $"{citation} Part 1 §11.2", findings);
                CheckLibraries20(elements, citation, findings);
                CheckProcedureClass(elements, $"{citation} Part 4 §8.5.7 Table 21", findings);
                CheckUntypedLinks(elements, profile, $"{citation} Part 1 §11.3", findings);
                CheckNodeIdTypes(elements, profile, $"{citation} Part 5-1 §8.10.2 Table 6", findings);
                break;
        }

        return findings;
    }

    /// <summary>
    /// MTP 2.0 Part 1 §11.2 — each table-of-contents entry under <c>ModuleTypePackage</c> always carries an
    /// <c>AspectSetReference</c> whose <c>AspectRef</c> is the ObjectID of its aspect's InstanceHierarchy. Checked
    /// for the three aspect sets the panel reads. A broken link leaves its whole aspect unread,
    /// so it is reported at the hop where it breaks.
    /// </summary>
    private static void CheckAspectSets20(CAEXDocument document, string rule, List<string> findings)
    {
        var moduleTypePackage = MtpModelExtractor.FindModuleTypePackage(document);
        if (moduleTypePackage is null) return;

        (string Suc, string Consequence)[] sets =
        [
            (ServiceSetSuc, NoServicesConsequence),
            (Mtp20Profile.DataAssemblySetSuc, "no service variables can be resolved and nothing can be monitored or controlled"),
            (Mtp20Profile.ServerAssemblySetSuc, "no OPC UA server or endpoint can be found"),
        ];

        foreach (var (suc, consequence) in sets)
        {
            var set = moduleTypePackage.InternalElement.FirstOrDefault(e => e.RefBaseSystemUnitPath == suc);
            var aspectRef = Mtp20Profile.AspectRef(moduleTypePackage, suc)?.Trim();

            string? found;
            if (set is null)
            {
                found = $"no '{suc}' element under ModuleTypePackage";
            }
            else if (string.IsNullOrWhiteSpace(aspectRef))
            {
                found = $"a '{set.Name}' set without an {AspectSetReferenceClass} carrying AspectRef";
            }
            else if (Mtp20Profile.AspectHierarchy(document, moduleTypePackage, suc) is null)
            {
                found = $"an AspectRef '{aspectRef}' on '{set.Name}' that matches no InstanceHierarchy ID";
            }
            else
            {
                continue;
            }

            findings.Add(
                $"{rule}: the ModuleTypePackage's '{suc}' must carry an {AspectSetReferenceClass} whose "
                + $"AspectRef holds the ID of the hierarchy it describes. This MTP has {found}. "
                + $"Consequently {consequence}.");
        }
    }

    /// <summary>
    /// MTP 2.0 — DataAssemblies and OPC UA servers and items use the renamed 2.0 libraries: MTPDataAssemblySUCLib
    /// (Part 3 §8.6.2), MTPServerAssemblySUCLib and MTPServerAssemblyICLib (Part 5 §8.4.2, §8.4.6). An element still
    /// declared against an MTP 1.1 library is not read by the 2.0 profile, so it is reported, one finding per
    /// library, with the first offending path as the example.
    /// </summary>
    private static void CheckLibraries20(
        IReadOnlyList<InternalElementType> elements, string citation, List<string> findings)
    {
        (string Section, string OldLibrary, string NewLibrary, Func<InternalElementType, IEnumerable<string?>> Paths)[] libraries =
        [
            ("Part 3 §8.6.2", "MTPDataObjectSUCLib", "MTPDataAssemblySUCLib", e => [e.RefBaseSystemUnitPath]),
            ("Part 5 §8.4.2", "MTPCommunicationSUCLib", "MTPServerAssemblySUCLib", e => [e.RefBaseSystemUnitPath]),
            ("Part 5 §8.4.6", "MTPCommunicationICLib", "MTPServerAssemblyICLib",
                e => e.ExternalInterface.Select(i => i.RefBaseClassPath)),
        ];

        foreach (var (section, oldLibrary, newLibrary, paths) in libraries)
        {
            var prefix = oldLibrary + "/";
            var offending = elements
                .SelectMany(paths)
                .Where(path => path is not null && path.StartsWith(prefix, StringComparison.Ordinal))
                .ToList();

            if (offending.Count == 0) continue;

            findings.Add(
                $"{citation} {section}: MTP 2.0 renamed '{oldLibrary}' to '{newLibrary}'. This MTP declares "
                + $"{offending.Count} element(s) against the MTP 1.1 library (e.g. '{offending[0]}'), so they are "
                + "not read as MTP 2.0. If the file is MTP 1.1, read it as MTP 1.1.");
        }
    }

    /// <summary>
    /// Deviation 1 — Blatt 1 §8.3 requires an AspectSetReference whose AspectRef holds the ID of the service
    /// hierarchy. The ID is compared as the extractor compares it, so a reference that yields no services is
    /// always reported.
    /// </summary>
    private static void CheckAspectReference(
        CAEXDocument document, IReadOnlyList<InternalElementType> elements, string citation, List<string> findings)
    {
        var serviceSet = elements.FirstOrDefault(e => e.RefBaseSystemUnitPath == ServiceSetSuc);
        if (serviceSet is null) return;

        var reference = serviceSet.ExternalInterface
            .FirstOrDefault(i => i.RefBaseClassPath == AspectSetReferenceClass);
        var aspectRef = reference?.Attribute["AspectRef"]?.Value;

        string found;
        if (reference is null)
        {
            var refUri = serviceSet.ExternalInterface
                .Select(i => i.Attribute["refURI"]?.Value)
                .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

            found = refUri is null
                ? "no aspect reference at all"
                : $"an ExternalDataConnector with refURI '{refUri}', which names the hierarchy instead of "
                  + "identifying it, and which the standard defines only for attachment references";
        }
        else if (string.IsNullOrWhiteSpace(aspectRef))
        {
            found = $"an {AspectSetReferenceClass} without an AspectRef value";
        }
        else if (!document.CAEXFile.InstanceHierarchy
                     .Any(h => string.Equals(h.ID, aspectRef, StringComparison.OrdinalIgnoreCase)))
        {
            found = $"an AspectRef '{aspectRef}' that matches no InstanceHierarchy ID";
        }
        else
        {
            return;
        }

        findings.Add(
            $"{citation} Blatt 1 §8.3: the ServiceSet must carry an {AspectSetReferenceClass} whose "
            + $"AspectRef attribute holds the service hierarchy's ID. This MTP has {found}. "
            + $"Consequently {NoServicesConsequence}.");
    }

    /// <summary>
    /// Deviation 2 — the Procedure class path is fixed: Blatt 4 Table 30 in 1.1, Part 4 §8.5.7 Table 21 in 2.0,
    /// both <c>MTPServiceSUCLib/Service/Procedure</c>.
    /// </summary>
    private static void CheckProcedureClass(
        IReadOnlyList<InternalElementType> elements, string rule, List<string> findings)
    {
        foreach (var wrong in new[] { "MTPServiceSUCLib/Procedure", "MTPServiceSUCLib/ServiceProcedure" })
        {
            var count = elements.Count(e => e.RefBaseSystemUnitPath == wrong);
            if (count == 0) continue;

            findings.Add(
                $"{rule}: procedures must use the system-unit class "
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
    /// Deviation 4 — an ID link must be marked with IDLinkAttributeType: Blatt 1 Table 7 in 1.1, Part 1 §11.3 in 2.0.
    /// Detected by finding attributes that carry a resolvable OPCUAItem GUID but no
    /// RefAttributeType at all; the extractor cannot infer intent from a bare value.
    /// </summary>
    private static void CheckUntypedLinks(
        IReadOnlyList<InternalElementType> elements, MtpProfile profile, string rule, List<string> findings)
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
            $"{rule}: an ID link must set its RefAttributeType to "
            + $"'MTPATLib/IDReferenceType/{IdLinkAttributeType}'. This MTP has {untyped} attribute(s) "
            + "holding an OPC UA item reference with no RefAttributeType, so they cannot be "
            + "distinguished from static values and are not read as node references.");
    }

    /// <summary>
    /// Deviation 5 — Blatt 5.1 Table 33 in 1.1, Part 5-1 §8.10.2 Table 6 in 2.0: an item's <c>Identifier</c> declares its node-ID kind through an
    /// attribute type derived from <c>OPCUABaseNodeIDType</c>. Items with no type, or only the base type, are
    /// still read through <see cref="NodeKindResolver"/>'s <c>AttributeDataType</c> fallback; this reports that
    /// once for the whole file, and says how many could not be typed even that way.
    /// </summary>
    private static void CheckNodeIdTypes(
        IReadOnlyList<InternalElementType> elements, MtpProfile profile, string rule, List<string> findings)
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
            $"{rule}: an OPC UA item's Identifier must declare its node-ID "
            + $"kind through an attribute type derived from '{NodeKindResolver.BaseNodeIdType}'. This MTP has "
            + $"{fallbacks.Count} Identifier(s) with no type or only the base type, so {consequence}.");
    }
}
