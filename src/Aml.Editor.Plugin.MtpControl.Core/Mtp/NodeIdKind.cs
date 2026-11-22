namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// The OPC UA <c>NodeId</c> encoding declared for a node, taken from the <c>Identifier</c>
/// attribute's <c>RefAttributeType</c> (<c>OPCUAStringNodeIDType</c>, <c>OPCUANumericNodeIDType</c>,
/// <c>OPCUAGuidNodeIDType</c>, <c>OPCUAOpaqueNodeIDType</c>, in either the MTP 1.1 or the MTP 2.0
/// library) or, when the attribute declares no derived type, from its <c>AttributeDataType</c> — see
/// <see cref="NodeKindResolver"/>.
///
/// <see cref="Unknown"/> is the result for a derived type the extractor does not recognise, or for a
/// fallback whose <c>AttributeDataType</c> maps to no kind. It must never be treated as
/// <see cref="String"/>: an OPC UA client builds a completely different wire representation for
/// each kind, and guessing wrong yields a <c>NodeId</c> that looks plausible but resolves to
/// nothing on the server (or, worse, to the wrong node) — exactly the silent failure this type
/// exists to prevent.
/// </summary>
public enum NodeIdKind
{
    /// <summary>Unrecognised or absent. Never resolve this as if it were <see cref="String"/>.</summary>
    Unknown = 0,

    /// <summary>A string identifier (<c>OPCUAStringNodeIDType</c>). The only kind seen in real data.</summary>
    String,

    /// <summary>An unsigned integer identifier (<c>OPCUANumericNodeIDType</c>).</summary>
    Numeric,

    /// <summary>A GUID identifier (<c>OPCUAGuidNodeIDType</c>).</summary>
    Guid,

    /// <summary>An opaque byte-string identifier (<c>OPCUAOpaqueNodeIDType</c>).</summary>
    Opaque
}
