namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// One service of the PEA. <paramref name="Nodes"/> is keyed by MTP variable name
/// (<c>StateCur</c>, <c>CommandOp</c>, <c>CommandEn</c>, …); a variable the MTP does not declare
/// is simply absent, and the panel renders that service as present-but-uncontrollable rather than
/// failing.
/// <para><paramref name="ElementId"/> is the CAEX <c>ID</c> of the aspect-hierarchy
/// <c>Service</c> element this model was extracted from — the handle
/// <see cref="ServiceElementLocator"/> resolves when the panel asks the editor to select the
/// service in its tree. <see cref="string.Empty"/> when the element declares no <c>ID</c>; that
/// is a navigation gap, not a control one, so it produces no extraction warning.</para>
/// <para><b>Construct this with named arguments.</b> <paramref name="ElementName"/>,
/// <paramref name="ElementId"/> and <paramref name="RefId"/> are three adjacent <c>string</c>
/// parameters, so a positional call site that gets their order wrong compiles cleanly and binds
/// the wrong values — the row would then be named after an element id, or the tree jump would
/// resolve nothing. Every construction site in this repo uses named arguments by convention; keep
/// it that way.</para>
/// </summary>
public sealed record ServiceModel(
    string ElementName,
    string ElementId,
    string RefId,
    string? TagName,
    string? TagDescription,
    IReadOnlyList<ProcedureModel> Procedures,
    IReadOnlyDictionary<string, NodeRef> Nodes)
{
    /// <summary>
    /// What the operator sees. <c>TagName</c> is the human-readable label the vendor HMI shows
    /// ("MoveDrill X"); the CAEX element name ("MTP_GVL_MoveX_Axis") is the fallback.
    /// </summary>
    public string DisplayName =>
        string.IsNullOrWhiteSpace(TagName) ? ElementName : TagName!;
}
