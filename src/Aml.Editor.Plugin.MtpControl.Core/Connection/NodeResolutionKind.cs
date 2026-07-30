namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// How — and how trustworthily — one MTP-declared node was bound to a live server node.
/// </summary>
public enum NodeResolutionKind
{
    /// <summary>The MTP named a namespace URI and the server advertises it. Trustworthy.</summary>
    ResolvedByUri,

    /// <summary>
    /// The MTP baked in a bare namespace index at export time and that index exists on this server.
    /// Usable but <em>unverified</em>: nothing proves the index still means what the exporter meant.
    /// Namespace indices can shift between server restarts, so this either fails every read with
    /// BadNodeIdUnknown or — worse — succeeds against the wrong node. Surfaced distinctly so a
    /// panel can say so.
    /// </summary>
    ResolvedByBakedIndex,

    /// <summary>No NodeId could be built. The owning service degrades per spec §8.</summary>
    Unresolved
}
