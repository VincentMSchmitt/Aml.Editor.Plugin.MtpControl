namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

public sealed record SubscriptionOptions(
    TimeSpan PublishingInterval,
    TimeSpan SamplingInterval,
    uint QueueSize,
    bool DiscardOldest,
    uint KeepAliveCount,
    uint LifetimeCount,
    TimeSpan ReconnectPeriod)
{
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
