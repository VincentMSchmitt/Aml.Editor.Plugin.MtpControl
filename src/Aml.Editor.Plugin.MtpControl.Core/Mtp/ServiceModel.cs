namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// One service of the PEA. <paramref name="Nodes"/> is keyed by MTP variable name
/// (<c>StateCur</c>, <c>CommandOp</c>, <c>CommandEn</c>, …); a variable the MTP does not declare
/// is simply absent, and the panel renders that service as present-but-uncontrollable rather than
/// failing.
/// </summary>
public sealed record ServiceModel(
    string ElementName,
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
