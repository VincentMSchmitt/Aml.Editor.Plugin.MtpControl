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
    /// <summary>Start the panel in Monitor rather than Control mode. Spec §7.4.</summary>
    public bool StartInMonitorMode { get; set; } = true;

    /// <summary>Ask before Stop/Abort/Hold.</summary>
    public bool ConfirmDisruptiveCommands { get; set; } = true;

    /// <summary>Double-clicking a service row shows that service in the editor's AML tree
    /// (spec 2026-08-15 §5). Off leaves the double-click as two ordinary expand toggles. The
    /// context-menu route is not affected by this setting.</summary>
    public bool SelectInTreeOnDoubleClick { get; set; } = true;

    /// <summary>Repack the source .mtp on every save of its extracted .aml, with no confirmation.
    /// Off by default: repacking replaces a file on disk, and an unprompted destructive default is
    /// the wrong side to err on even with the .bak the repacker leaves behind.</summary>
    public bool AutoRepackOnSave { get; set; } = false;

    /// <summary>Notify when an MTP is loaded that this plugin did not extract, and therefore cannot
    /// repack — the user probably wanted the plugin's own "Open MTP file" command.</summary>
    public bool WarnWhenMtpNotOpenedAsContainer { get; set; } = true;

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
