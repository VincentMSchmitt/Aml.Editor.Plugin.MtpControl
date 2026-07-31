using Opc.Ua;
using Aml.Editor.Plugin.MtpControl.Core.Connection;

namespace Aml.Editor.Plugin.MtpControl.Core.Settings;

/// <summary>
/// This plugin's persisted behaviour. Everything here is a *global* default (parent spec §5's
/// "Scoping"); the endpoint, session name, application name and timeouts are per-PEA and
/// session-scoped instead — held by the WPF shell, never here (phase 7 design spec §1.1).
/// </summary>
public sealed class PluginSettings
{
    /// <summary>Extract a picked container's embedded .aml and hand it to the editor when opened via
    /// the "Open MTP file…" toolbar button.</summary>
    public bool OpenAmlInEditor { get; set; } = true;

    /// <summary>Gates the Settings window's Connection-tab "Apply to MTP" action (spec §6.3). When
    /// false, an edited endpoint stays a session-only override.</summary>
    public bool WriteEndpointToMtp { get; set; } = true;

    /// <summary>Start the panel in Monitor rather than Control mode. Spec §7.4.</summary>
    public bool StartInMonitorMode { get; set; } = true;

    /// <summary>Ask before Stop/Abort/Hold.</summary>
    public bool ConfirmDisruptiveCommands { get; set; } = true;

    // Security (spec §5, Security tab)
    public MessageSecurityMode SecurityMode { get; set; } = MessageSecurityMode.None;
    public string SecurityPolicyUri { get; set; } = SecurityPolicies.None;

    // Identity (spec §5, Identity tab). Passwords are never stored here — see IdentityKind's doc comment.
    public IdentityKind Identity { get; set; } = IdentityKind.Anonymous;
    public string? IdentityUserName { get; set; }
    public string? IdentityCertificateThumbprint { get; set; }
    public string? IdentityCertificatePfxPath { get; set; }

    // Subscriptions (spec §5, Subscriptions tab) — direct mirror of SubscriptionOptions
    public TimeSpan PublishingInterval { get; set; } = SubscriptionOptions.Default.PublishingInterval;
    public TimeSpan SamplingInterval { get; set; } = SubscriptionOptions.Default.SamplingInterval;
    public uint QueueSize { get; set; } = SubscriptionOptions.Default.QueueSize;
    public bool DiscardOldest { get; set; } = SubscriptionOptions.Default.DiscardOldest;
    public uint KeepAliveCount { get; set; } = SubscriptionOptions.Default.KeepAliveCount;
    public uint LifetimeCount { get; set; } = SubscriptionOptions.Default.LifetimeCount;

    /// <summary>UI-grouped with "Retry & reconnect" per spec §5, but this is a SubscriptionOptions
    /// field, not a RetryOptions one — it drives SessionReconnectHandler timing, not the initial
    /// connect retry loop.</summary>
    public TimeSpan ReconnectPeriod { get; set; } = SubscriptionOptions.Default.ReconnectPeriod;

    // Retry & reconnect (spec §5, initial-connect half) — direct mirror of RetryOptions
    public int RetryAttempts { get; set; } = RetryOptions.Default.Attempts;
    public TimeSpan RetryInitialDelay { get; set; } = RetryOptions.Default.InitialDelay;
    public TimeSpan RetryMaxDelay { get; set; } = RetryOptions.Default.MaxDelay;
    public TimeSpan RetryAttemptTimeout { get; set; } = RetryOptions.Default.AttemptTimeout;
}
