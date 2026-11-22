using Aml.Engine.CAEX;

namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// The outcome of deciding one <c>Identifier</c>'s node-ID kind.
/// </summary>
/// <param name="Kind">The kind decided on; <see cref="NodeIdKind.Unknown"/> when nothing the file says settles it.</param>
/// <param name="FromAttributeDataType">
/// True when the attribute declared no derived node-ID type, so the kind had to be read from its
/// <c>AttributeDataType</c> instead — a VDI/VDE/NAMUR 2658-5.1 Table 33 deviation the file is warned about,
/// even when the data type turns out to be unmapped and <see cref="Kind"/> stays <see cref="NodeIdKind.Unknown"/>.
/// </param>
public readonly record struct NodeKindResolution(NodeIdKind Kind, bool FromAttributeDataType);

/// <summary>
/// Decides the OPC UA <c>NodeId</c> encoding of an <c>OPCUAItem</c>'s <c>Identifier</c> attribute. Shared by
/// every MTP version and deliberately not part of <see cref="Profiles.MtpProfile"/>.
///
/// VDI/VDE/NAMUR 2658-5.1 Table 33 says the kind is "indicated via a corresponding AT derived from the AT
/// <c>OPCUABaseNodeIDType</c>". That explicit type always wins, and is matched on its last path segment so
/// both the MTP 1.1 (<c>MTPCommunicationATLib/OPCUAStringNodeIDType</c>) and MTP 2.0
/// (<c>MTPServerAssemblyATLib/OPCUABaseNodeIDType/OPCUAStringNodeIDType</c>) libraries resolve.
///
/// With no type at all (the TIA Portal 1.1 exporter), or only the base <c>OPCUABaseNodeIDType</c> (ABB), the
/// kind is read from <c>AttributeDataType</c> exactly as TIA documents it in its own attribute description:
/// <c>xs:string</c> → String, <c>xs:ID</c> → Guid, <c>xs:base64Binary</c> → Opaque, integer types → Numeric.
/// This is the one sanctioned exception to "no vendor dialects", and it is never silent:
/// <see cref="ConformanceChecker"/> reports it once per file. It is not value-shape guessing — an unmapped
/// data type, or a derived type that is not one of the four, still yields <see cref="NodeIdKind.Unknown"/>.
/// </summary>
public static class NodeKindResolver
{
    /// <summary>The base attribute type every node-ID type derives from (VDI/VDE/NAMUR 2658-5.1 Table 33).</summary>
    public const string BaseNodeIdType = "OPCUABaseNodeIDType";

    /// <summary>The XML Schema integer types, any of which maps to <see cref="NodeIdKind.Numeric"/>.</summary>
    private static readonly HashSet<string> IntegerTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "integer", "int", "long", "short", "byte",
        "unsignedInt", "unsignedLong", "unsignedShort", "unsignedByte",
        "nonNegativeInteger", "positiveInteger", "nonPositiveInteger", "negativeInteger",
    };

    /// <summary>Decides the node-ID kind of one <c>Identifier</c> attribute.</summary>
    /// <param name="identifier">The item's <c>Identifier</c> attribute; null when the item has none.</param>
    /// <returns>The kind, and whether it had to come from <c>AttributeDataType</c>.</returns>
    public static NodeKindResolution Resolve(AttributeType? identifier)
    {
        if (identifier is null) return new NodeKindResolution(NodeIdKind.Unknown, FromAttributeDataType: false);

        var refType = identifier.RefAttributeType?.Trim();
        var typeName = string.IsNullOrEmpty(refType) ? null : refType[(refType.LastIndexOf('/') + 1)..];

        if (typeName is not null && typeName != BaseNodeIdType)
        {
            var explicitKind = typeName switch
            {
                "OPCUAStringNodeIDType" => NodeIdKind.String,
                "OPCUANumericNodeIDType" => NodeIdKind.Numeric,
                "OPCUAGuidNodeIDType" => NodeIdKind.Guid,
                "OPCUAOpaqueNodeIDType" => NodeIdKind.Opaque,
                _ => NodeIdKind.Unknown
            };

            return new NodeKindResolution(explicitKind, FromAttributeDataType: false);
        }

        return new NodeKindResolution(FromDataType(identifier.AttributeDataType), FromAttributeDataType: true);
    }

    /// <summary>
    /// The TIA-documented mapping. The local name is compared case-insensitively because TIA's own
    /// description spells it <c>xs:Base64Binary</c> while XML Schema spells it <c>xs:base64Binary</c>.
    /// </summary>
    private static NodeIdKind FromDataType(string? attributeDataType)
    {
        const string prefix = "xs:";

        var dataType = attributeDataType?.Trim();
        if (dataType is null || !dataType.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return NodeIdKind.Unknown;
        }

        var localName = dataType[prefix.Length..];

        if (localName.Equals("string", StringComparison.OrdinalIgnoreCase)) return NodeIdKind.String;
        if (localName.Equals("ID", StringComparison.OrdinalIgnoreCase)) return NodeIdKind.Guid;
        if (localName.Equals("base64Binary", StringComparison.OrdinalIgnoreCase)) return NodeIdKind.Opaque;
        return IntegerTypes.Contains(localName) ? NodeIdKind.Numeric : NodeIdKind.Unknown;
    }
}
