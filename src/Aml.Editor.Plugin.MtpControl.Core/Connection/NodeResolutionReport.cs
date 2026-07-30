namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// Every node of every service, with how it bound. Returned by
/// <see cref="IPeaConnection.ConnectAsync"/> so the caller learns the quality of every binding at
/// connect time rather than discovering it one failed read at a time.
/// </summary>
public sealed record NodeResolutionReport(IReadOnlyDictionary<string, NodeResolution> ByKey)
{
    /// <summary>Keys are service-scoped, because variable names repeat across services.</summary>
    public static string Key(string serviceRefId, string variableName) =>
        $"{serviceRefId}/{variableName}";

    public int ResolvedByUriCount => Count(NodeResolutionKind.ResolvedByUri);

    public int ResolvedByBakedIndexCount => Count(NodeResolutionKind.ResolvedByBakedIndex);

    public int UnresolvedCount => Count(NodeResolutionKind.Unresolved);

    private int Count(NodeResolutionKind kind) => ByKey.Values.Count(r => r.Kind == kind);
}
