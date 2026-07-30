namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// The initial-connect retry schedule. Deliberately separate from reconnect timing: a failure here
/// is a configuration problem, and a patient backoff must never throttle recovery from a transient
/// runtime drop (parent §4.4).
/// </summary>
public sealed record RetryOptions(
    int Attempts, TimeSpan InitialDelay, TimeSpan MaxDelay, TimeSpan AttemptTimeout)
{
    public static RetryOptions Default { get; } = new(
        Attempts: 3,
        InitialDelay: TimeSpan.FromSeconds(2),
        MaxDelay: TimeSpan.FromSeconds(10),
        AttemptTimeout: TimeSpan.FromSeconds(15));

    /// <summary>
    /// The waits between attempts — one fewer than <see cref="Attempts"/>, doubling and capped at
    /// <see cref="MaxDelay"/>. Exposed so the schedule is testable without waiting (spec §8.1).
    /// </summary>
    public IEnumerable<TimeSpan> Delays()
    {
        var delay = InitialDelay;
        for (var i = 1; i < Attempts; i++)
        {
            // Capping the stored value (not just what's yielded) keeps the doubling bounded —
            // otherwise a large Attempts count doubles an ever-growing raw value indefinitely and
            // eventually overflows TimeSpan's range.
            delay = delay > MaxDelay ? MaxDelay : delay;
            yield return delay;
            delay *= 2;
        }
    }

    internal void Validate()
    {
        if (Attempts <= 0)
            throw new ArgumentException("Attempts must be at least 1.", nameof(Attempts));
        if (InitialDelay < TimeSpan.Zero)
            throw new ArgumentException("InitialDelay cannot be negative.", nameof(InitialDelay));
        if (MaxDelay < InitialDelay)
            throw new ArgumentException("MaxDelay cannot be less than InitialDelay.", nameof(MaxDelay));
        if (AttemptTimeout <= TimeSpan.Zero)
            throw new ArgumentException("AttemptTimeout must be positive.", nameof(AttemptTimeout));
    }
}
