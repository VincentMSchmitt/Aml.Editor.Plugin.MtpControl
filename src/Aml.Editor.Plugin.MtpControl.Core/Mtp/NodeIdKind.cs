namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// The OPC UA <c>NodeId</c> encoding declared for a node, taken from the <c>Identifier</c>
/// attribute's <c>RefAttributeType</c> in <c>MTPCommunicationATLib</c>
/// (<c>OPCUAStringNodeIDType</c>, <c>OPCUANumericNodeIDType</c>, <c>OPCUAGuidNodeIDType</c>,
/// <c>OPCUAOpaqueNodeIDType</c>).
///
/// <see cref="Unknown"/> is the result for a type the extractor does not recognise, or for an
/// attribute that carries no <c>RefAttributeType</c> at all. It must never be treated as
/// <see cref="String"/>: an OPC UA client builds a completely different wire representation for
/// each kind, and guessing wrong yields a <c>NodeId</c> that looks plausible but resolves to
/// nothing on the server (or, worse, to the wrong node) — exactly the silent failure this type
/// exists to prevent.
/// </summary>
public enum NodeIdKind
{
    Unknown = 0,
    String,
    Numeric,
    Guid,
    Opaque
}
