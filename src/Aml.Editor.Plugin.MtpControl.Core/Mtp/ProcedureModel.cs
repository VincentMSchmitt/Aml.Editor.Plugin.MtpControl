namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// One procedure of a service. <paramref name="ProcedureId"/> is <c>null</c> when the MTP's
/// <c>ProcedureID</c> attribute is missing or malformed — distinct from a legitimately declared
/// <c>0</c>, and distinct from the value the panel would otherwise write to <c>ProcedureOp</c> on
/// live process equipment. <paramref name="Nodes"/> holds the per-procedure health view
/// (<c>WQC</c>, keyed the same way as <see cref="ServiceModel.Nodes"/>); a procedure with no
/// matching <c>ProcedureHealthView</c> gets an empty dictionary rather than a missing member.
/// </summary>
public sealed record ProcedureModel(
    string Name,
    int? ProcedureId,
    bool IsSelfCompleting,
    string? Classification,
    string RefId,
    IReadOnlyDictionary<string, NodeRef> Nodes);
