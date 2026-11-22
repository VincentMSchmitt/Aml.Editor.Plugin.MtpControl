namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// One OPC UA node as declared by the MTP.
/// </summary>
/// <param name="Namespace">
/// The raw value of the item's <c>Namespace</c> attribute. Deliberately a string, because the two
/// real sample files disagree on its form: one declares a namespace URI
/// (<c>CODESYSSPV3/3S/IecVarAccess_Oliver</c>), the other a bare index (<c>4</c>) baked in at
/// export time. Resolution against the session's NamespaceTable happens at connect time, not here.
/// </param>
/// <param name="Identifier">The node identifier, e.g. <c>|var|CODESYS Control Win V3.…</c>.</param>
/// <param name="Access">The declared access level; the fixtures use 1 and 3.</param>
/// <param name="Kind">
/// The OPC UA <c>NodeId</c> encoding this identifier must be built as, decided by
/// <see cref="NodeKindResolver"/>: from the <c>Identifier</c> attribute's own <c>RefAttributeType</c> when it
/// names one of the four derived node-ID types, otherwise — no type, or only the base
/// <c>OPCUABaseNodeIDType</c> — from its <c>AttributeDataType</c>, with a conformance warning on the model.
/// Every real file seen so far yields only <see cref="NodeIdKind.String"/>. Anything neither route
/// settles is <see cref="NodeIdKind.Unknown"/> — never a blind default to <see cref="NodeIdKind.String"/>.
/// </param>
public sealed record NodeRef(string Namespace, string Identifier, byte Access, NodeIdKind Kind);
