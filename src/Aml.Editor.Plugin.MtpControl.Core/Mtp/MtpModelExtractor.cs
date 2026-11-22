using Aml.Editor.Plugin.MtpControl.Core.Endpoint;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Aml.Engine.CAEX;
using Aml.Engine.CAEX.Extensions;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// Turns a CAEX document into a <see cref="PeaModel"/>.
///
/// Every element is located by its <c>RefBaseSystemUnitPath</c> or <c>RefBaseClassPath</c> and by
/// GUID reference links — never by document position and never by display name. This is what makes
/// the parser vendor-neutral: a module that nests its aspects differently still resolves, and one
/// that renames its hierarchies still resolves.
///
/// Everything version-specific comes from the <see cref="MtpProfile"/> passed in: the class paths, and the
/// three steps <see cref="MtpProfile.LocateDataAssemblies"/>, <see cref="MtpProfile.LocateServers"/> (through
/// <see cref="EndpointResolver"/>) and <see cref="MtpProfile.ResolveAccess"/>. The plugin reaches this through
/// <see cref="MtpLoader"/>, which picks the profile.
/// </summary>
public static class MtpModelExtractor
{
    /// <summary>Extracts the PEA model — services, procedures, nodes and endpoints — from a document.</summary>
    /// <param name="document">The MTP document to read.</param>
    /// <param name="profile">The version profile to read it with.</param>
    /// <returns>
    /// The model, or a failure describing why nothing usable could be read. Per-service problems
    /// degrade that service and land in the model's warnings rather than failing the whole extract.
    /// </returns>
    public static ExtractionResult<PeaModel> Extract(CAEXDocument document, MtpProfile profile)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(profile);

        var moduleTypePackage = FindModuleTypePackage(document);

        if (moduleTypePackage is null)
        {
            return ExtractionResult<PeaModel>.Fail(
                "This document contains no ModuleTypePackage element — it is not an MTP.");
        }

        var warnings = new List<string>();
        warnings.AddRange(ConformanceChecker.Check(document, profile));
        var services = ExtractServices(document, moduleTypePackage, profile, warnings);
        var endpoints = EndpointResolver.Resolve(document, profile);

        return ExtractionResult<PeaModel>.Ok(new PeaModel(
            ModuleName: moduleTypePackage.Name,
            Services: services,
            EndpointCandidates: endpoints,
            Warnings: warnings));
    }

    private static IReadOnlyList<ServiceModel> ExtractServices(
        CAEXDocument document, InternalElementType moduleTypePackage, MtpProfile profile, List<string> warnings)
    {
        var serviceSet = moduleTypePackage.InternalElement
            .FirstOrDefault(e => e.RefBaseSystemUnitPath == MtpProfile.ServiceSetSuc);

        if (serviceSet is null) return [];

        var aspectId = serviceSet.ExternalInterface
            .FirstOrDefault(i => i.RefBaseClassPath == MtpProfile.AspectSetReferenceClass)
            ?.Attribute["AspectRef"]?.Value;

        if (string.IsNullOrWhiteSpace(aspectId)) return [];

        // Match the hierarchy by ID, never by name — it is called "SERVICE" in both sample files,
        // but nothing in the standard guarantees that.
        var hierarchy = document.CAEXFile.InstanceHierarchy
            .FirstOrDefault(h => string.Equals(h.ID, aspectId, StringComparison.OrdinalIgnoreCase));

        if (hierarchy is null) return [];

        return BuildServices(document, moduleTypePackage, hierarchy, profile, warnings);
    }

    private static IReadOnlyList<ServiceModel> BuildServices(
        CAEXDocument document,
        InternalElementType moduleTypePackage,
        InstanceHierarchyType hierarchy,
        MtpProfile profile,
        List<string> warnings)
    {
        var dataAssemblies = profile.LocateDataAssemblies(document, moduleTypePackage).ToList();
        var instancesByRefId = IndexByRefId(dataAssemblies, profile.ServiceControlSuc);
        var healthViewsByRefId = IndexByRefId(dataAssemblies, profile.ProcedureHealthViewSuc);
        var itemsById = FindOpcUaItems(document, profile);

        return hierarchy
            .Descendants<InternalElementType>()
            .Where(e => e.RefBaseSystemUnitPath == MtpProfile.ServiceSuc)
            .Select(service =>
            {
                var serviceName = service.Name ?? string.Empty;
                var refId = service.Attribute["RefID"]?.Value ?? string.Empty;
                instancesByRefId.TryGetValue(refId, out var instance);

                if (instance is null)
                {
                    warnings.Add(string.IsNullOrWhiteSpace(refId)
                        ? $"Service '{serviceName}': no RefID declared, so its ServiceControl instance could not be found."
                        : $"Service '{serviceName}': no ServiceControl instance matches RefID '{refId}'.");
                }

                return new ServiceModel(
                    ElementName: serviceName,
                    ElementId: service.ID ?? string.Empty,
                    RefId: refId,
                    TagName: instance?.Attribute["TagName"]?.Value,
                    TagDescription: instance?.Attribute["TagDescription"]?.Value,
                    Procedures: service.InternalElement
                        .Where(p => p.RefBaseSystemUnitPath == MtpProfile.ProcedureSuc)
                        .Select(p => ToProcedureModel(p, serviceName, healthViewsByRefId, itemsById, profile, warnings))
                        .ToList(),
                    Nodes: instance is null
                        ? new Dictionary<string, NodeRef>()
                        : ResolveNodes($"Service '{serviceName}'", instance, itemsById, profile, warnings));
            })
            .ToList();
    }

    /// <summary>
    /// DataAssembly instances of class <paramref name="classPath"/>, keyed by the RefID they share with the
    /// service or procedure they belong to. The link is by attribute VALUE equality, not by element ID and
    /// not by name; procedures use the same convention one level down, via their health view (spec §7.2).
    /// </summary>
    private static Dictionary<string, InternalElementType> IndexByRefId(
        IEnumerable<InternalElementType> dataAssemblies, string classPath)
    {
        var instances = new Dictionary<string, InternalElementType>(StringComparer.OrdinalIgnoreCase);

        foreach (var element in dataAssemblies)
        {
            if (element.RefBaseSystemUnitPath != classPath) continue;

            var refId = element.Attribute["RefID"]?.Value;
            if (!string.IsNullOrWhiteSpace(refId)) instances[refId] = element;
        }

        return instances;
    }

    private static Dictionary<string, ExternalInterfaceType> FindOpcUaItems(CAEXDocument document, MtpProfile profile)
    {
        var items = new Dictionary<string, ExternalInterfaceType>(StringComparer.OrdinalIgnoreCase);

        foreach (var element in AllInternalElements(document))
        {
            foreach (var item in element.ExternalInterface)
            {
                if (item.RefBaseClassPath != profile.OpcUaItemClass) continue;
                if (!string.IsNullOrWhiteSpace(item.ID)) items[item.ID] = item;
            }
        }

        return items;
    }

    /// <summary>
    /// Every attribute on the instance whose RefAttributeType is an ID link points at an OPC UA
    /// item. Attributes with no RefAttributeType (TagName, TagDescription) are static MTP
    /// literals, not nodes, and are deliberately skipped here. Every link that fails to resolve is
    /// recorded in <paramref name="warnings"/>, naming <paramref name="ownerLabel"/> and the
    /// variable, rather than silently dropped (spec §8).
    /// </summary>
    private static Dictionary<string, NodeRef> ResolveNodes(
        string ownerLabel,
        InternalElementType instance,
        IReadOnlyDictionary<string, ExternalInterfaceType> itemsById,
        MtpProfile profile,
        List<string> warnings)
    {
        var nodes = new Dictionary<string, NodeRef>(StringComparer.Ordinal);

        foreach (var attribute in instance.Attribute)
        {
            var refType = attribute.RefAttributeType;
            if (refType is null || !refType.EndsWith(MtpProfile.IdLinkAttributeType, StringComparison.Ordinal))
            {
                continue;
            }

            var variableName = attribute.Name ?? string.Empty;
            var targetId = attribute.Value;

            if (string.IsNullOrWhiteSpace(targetId))
            {
                warnings.Add($"{ownerLabel}: variable '{variableName}' has a blank ID link target.");
                continue;
            }

            if (!itemsById.TryGetValue(targetId, out var item))
            {
                warnings.Add(
                    $"{ownerLabel}: variable '{variableName}' links to OPC UA item '{targetId}', which was not found.");
                continue;
            }

            var identifierAttribute = item.Attribute["Identifier"];
            var identifier = identifierAttribute?.Value?.Trim();
            var ns = item.Attribute["Namespace"]?.Value?.Trim();

            if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(ns))
            {
                warnings.Add($"{ownerLabel}: variable '{variableName}' is missing its Identifier or Namespace.");
                continue;
            }

            var access = profile.ResolveAccess(item, instance, attribute);
            var kind = ToNodeIdKind(identifierAttribute?.RefAttributeType, profile.NodeIdTypeLibPrefix);

            nodes[variableName] = new NodeRef(ns, identifier, access, kind);
        }

        return nodes;
    }

    /// <summary>
    /// Maps the <c>Identifier</c> attribute's own <c>RefAttributeType</c> to the NodeId encoding it
    /// declares. An unrecognised or absent type is <see cref="NodeIdKind.Unknown"/> — never
    /// defaulted to <see cref="NodeIdKind.String"/>, because silently guessing the encoding is the
    /// failure this type exists to prevent.
    /// </summary>
    private static NodeIdKind ToNodeIdKind(string? identifierRefAttributeType, string libraryPrefix)
    {
        if (identifierRefAttributeType is null) return NodeIdKind.Unknown;

        var prefix = libraryPrefix + "/";
        if (!identifierRefAttributeType.StartsWith(prefix, StringComparison.Ordinal)) return NodeIdKind.Unknown;

        return identifierRefAttributeType[prefix.Length..] switch
        {
            "OPCUAStringNodeIDType" => NodeIdKind.String,
            "OPCUANumericNodeIDType" => NodeIdKind.Numeric,
            "OPCUAGuidNodeIDType" => NodeIdKind.Guid,
            "OPCUAOpaqueNodeIDType" => NodeIdKind.Opaque,
            _ => NodeIdKind.Unknown
        };
    }

    /// <summary>The module's root element, wherever it sits.</summary>
    /// <param name="document">The document to search.</param>
    /// <returns>The first <see cref="MtpProfile.ModuleTypePackageSuc"/> element, or null when there is none.</returns>
    internal static InternalElementType? FindModuleTypePackage(CAEXDocument document) =>
        AllInternalElements(document).FirstOrDefault(e => e.RefBaseSystemUnitPath == MtpProfile.ModuleTypePackageSuc);

    /// <summary>
    /// Every InternalElement in the document, at any depth. `CAEXDocument.FindAll&lt;T&gt;()` does not
    /// exist in Aml.Engine 4.5.0; `Descendants&lt;T&gt;()` from Aml.Engine.CAEX.Extensions does.
    /// </summary>
    private static IEnumerable<InternalElementType> AllInternalElements(CAEXDocument document) =>
        document.CAEXFile.InstanceHierarchy
            .SelectMany(h => h.Descendants<InternalElementType>());

    private static ProcedureModel ToProcedureModel(
        InternalElementType element,
        string serviceName,
        IReadOnlyDictionary<string, InternalElementType> healthViewsByRefId,
        IReadOnlyDictionary<string, ExternalInterfaceType> itemsById,
        MtpProfile profile,
        List<string> warnings)
    {
        var procedureName = element.Name ?? string.Empty;
        var procedureIdRaw = element.Attribute["ProcedureID"]?.Value;

        int? procedureId = null;
        if (int.TryParse(procedureIdRaw, out var parsedId))
        {
            procedureId = parsedId;
        }
        else
        {
            var reason = string.IsNullOrWhiteSpace(procedureIdRaw)
                ? "no ProcedureID declared"
                : $"ProcedureID '{procedureIdRaw}' is not a valid integer";
            warnings.Add($"Service '{serviceName}', procedure '{procedureName}': {reason}.");
        }

        _ = bool.TryParse(element.Attribute["IsSelfCompleting"]?.Value, out var isSelfCompleting);

        var classification = element.Attribute["Classification"]?.Value;
        var refId = element.Attribute["RefID"]?.Value ?? string.Empty;

        healthViewsByRefId.TryGetValue(refId, out var healthView);

        return new ProcedureModel(
            Name: procedureName,
            ProcedureId: procedureId,
            IsSelfCompleting: isSelfCompleting,
            Classification: string.IsNullOrWhiteSpace(classification) ? null : classification,
            RefId: refId,
            Nodes: healthView is null
                ? new Dictionary<string, NodeRef>()
                : ResolveNodes(
                    $"Service '{serviceName}', procedure '{procedureName}'", healthView, itemsById, profile, warnings));
    }
}
