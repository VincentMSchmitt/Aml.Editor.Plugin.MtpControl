using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// One node's binding outcome. <paramref name="NodeId"/> is non-null exactly when
/// <paramref name="Kind"/> is not <see cref="NodeResolutionKind.Unresolved"/>;
/// <paramref name="Reason"/> is non-null exactly when it is.
/// </summary>
public sealed record NodeResolution(NodeResolutionKind Kind, NodeId? NodeId, string? Reason)
{
    internal static NodeResolution Ok(NodeResolutionKind kind, NodeId nodeId) => new(kind, nodeId, null);

    internal static NodeResolution Fail(string reason) =>
        new(NodeResolutionKind.Unresolved, null, reason);
}
