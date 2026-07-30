namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// One live subscription. Disposal removes its monitored items and the subscription itself; the
/// callback stops firing.
/// </summary>
public interface ISubscriptionHandle : IAsyncDisposable
{
    /// <summary>The nodes actually monitored — unresolved ones are omitted, not silently included.</summary>
    IReadOnlyList<NodeRefBinding> Monitored { get; }
}

/// <summary>A monitored node paired with how it was bound, so a caller can weigh its trustworthiness.</summary>
public sealed record NodeRefBinding(Mtp.NodeRef Node, NodeResolution Resolution);
