namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// How the OPC UA subscription that feeds the panel is set up. These values trade update latency
/// against load on the PEA's server.
/// </summary>
/// <param name="PublishingInterval">How often the server sends a batch of changes.</param>
/// <param name="SamplingInterval">How often the server samples each monitored item.</param>
/// <param name="QueueSize">How many samples the server queues per item between publishes.</param>
/// <param name="DiscardOldest">On a full queue, drop the oldest sample rather than the newest.</param>
/// <param name="KeepAliveCount">Publish intervals with no data before a keep-alive is sent.</param>
/// <param name="LifetimeCount">Publish intervals with no contact before the server drops the subscription.</param>
/// <param name="ReconnectPeriod">How long the SDK's reconnect handler waits between recovery attempts.</param>
public sealed record SubscriptionOptions(
    TimeSpan PublishingInterval,
    TimeSpan SamplingInterval,
    uint QueueSize,
    bool DiscardOldest,
    uint KeepAliveCount,
    uint LifetimeCount,
    TimeSpan ReconnectPeriod)
{
    /// <summary>A 500 ms publish over 250 ms sampling — responsive enough for an operator panel.</summary>
    public static SubscriptionOptions Default { get; } = new(
        PublishingInterval: TimeSpan.FromMilliseconds(500),
        SamplingInterval: TimeSpan.FromMilliseconds(250),
        QueueSize: 1,
        DiscardOldest: true,
        KeepAliveCount: 10,
        LifetimeCount: 1000,
        ReconnectPeriod: TimeSpan.FromSeconds(5));

    internal void Validate()
    {
        if (PublishingInterval <= TimeSpan.Zero)
            throw new ArgumentException("PublishingInterval must be positive.", nameof(PublishingInterval));
        if (SamplingInterval <= TimeSpan.Zero)
            throw new ArgumentException("SamplingInterval must be positive.", nameof(SamplingInterval));
        if (QueueSize == 0)
            throw new ArgumentException("QueueSize must be at least 1.", nameof(QueueSize));
        if (ReconnectPeriod <= TimeSpan.Zero)
            throw new ArgumentException("ReconnectPeriod must be positive.", nameof(ReconnectPeriod));
    }
}
