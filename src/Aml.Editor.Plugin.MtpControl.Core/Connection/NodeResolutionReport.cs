namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// Every node of every service, with how it bound. Returned by
/// <see cref="IPeaConnection.ConnectAsync"/> so the caller learns the quality of every binding at
/// connect time rather than discovering it one failed read at a time.
/// </summary>
public sealed record NodeResolutionReport(IReadOnlyDictionary<string, NodeResolution> ByKey)
{
    /// <summary>Keys are service-scoped, because variable names repeat across services.</summary>
    /// <param name="serviceRefId">The owning service's reference id.</param>
    /// <param name="variableName">The variable's name within that service.</param>
    /// <returns>The composite key this variable is recorded under.</returns>
    public static string Key(string serviceRefId, string variableName) =>
        $"{serviceRefId}/{variableName}";

    /// <summary>How many nodes bound via the server's own namespace URI — the trustworthy route.</summary>
    public int ResolvedByUriCount => Count(NodeResolutionKind.ResolvedByUri);

    /// <summary>How many fell back to the baked-in namespace index, which is a guess worth surfacing.</summary>
    public int ResolvedByBakedIndexCount => Count(NodeResolutionKind.ResolvedByBakedIndex);

    /// <summary>How many could not be bound at all; those variables cannot be read or written.</summary>
    public int UnresolvedCount => Count(NodeResolutionKind.Unresolved);

    private int Count(NodeResolutionKind kind) => ByKey.Values.Count(r => r.Kind == kind);
}
