using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Opc.Ua;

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

    /// <summary>Whether messages are signed, signed and encrypted, or neither.</summary>
    public MessageSecurityMode SecurityMode { get; set; } = MessageSecurityMode.None;

    /// <summary>The security policy URI to negotiate. Must agree with <see cref="SecurityMode"/>.</summary>
    public string SecurityPolicyUri { get; set; } = SecurityPolicies.None;

    // Identity (spec §5, Identity tab). Passwords are never stored here — see IdentityKind's doc comment.

    /// <summary>Which kind of identity to present when connecting.</summary>
    public IdentityKind Identity { get; set; } = IdentityKind.Anonymous;

    /// <summary>The user name for a <see cref="IdentityKind.UserName"/> identity. The password
    /// lives in the Windows Credential Manager, never here.</summary>
    public string? IdentityUserName { get; set; }

    /// <summary>Thumbprint of the Windows-store certificate to authenticate with. The fully
    /// functional route for a <see cref="IdentityKind.Certificate"/> identity.</summary>
    public string? IdentityCertificateThumbprint { get; set; }

    /// <summary>Path to a <c>.pfx</c> to authenticate with. Not yet usable end to end: there is no
    /// password prompt wired into the connect flow, so this falls back to anonymous.</summary>
    public string? IdentityCertificatePfxPath { get; set; }

    // Subscriptions (spec §5, Subscriptions tab) — direct mirror of SubscriptionOptions

    /// <summary>How often the server sends a batch of changes.</summary>
    public TimeSpan PublishingInterval { get; set; } = SubscriptionOptions.Default.PublishingInterval;

    /// <summary>How often the server samples each monitored item.</summary>
    public TimeSpan SamplingInterval { get; set; } = SubscriptionOptions.Default.SamplingInterval;

    /// <summary>How many samples the server queues per item between publishes.</summary>
    public uint QueueSize { get; set; } = SubscriptionOptions.Default.QueueSize;

    /// <summary>On a full queue, drop the oldest sample rather than the newest.</summary>
    public bool DiscardOldest { get; set; } = SubscriptionOptions.Default.DiscardOldest;

    /// <summary>Publish intervals with no data before the server sends a keep-alive.</summary>
    public uint KeepAliveCount { get; set; } = SubscriptionOptions.Default.KeepAliveCount;

    /// <summary>Publish intervals with no contact before the server drops the subscription.</summary>
    public uint LifetimeCount { get; set; } = SubscriptionOptions.Default.LifetimeCount;

    /// <summary>UI-grouped with "Retry &amp; reconnect" per spec §5, but this is a SubscriptionOptions
    /// field, not a RetryOptions one — it drives SessionReconnectHandler timing, not the initial
    /// connect retry loop.</summary>
    public TimeSpan ReconnectPeriod { get; set; } = SubscriptionOptions.Default.ReconnectPeriod;

    // Retry & reconnect (spec §5, initial-connect half) — direct mirror of RetryOptions

    /// <summary>How many connect attempts to make in total, including the first.</summary>
    public int RetryAttempts { get; set; } = RetryOptions.Default.Attempts;

    /// <summary>The wait before the second attempt; doubles thereafter.</summary>
    public TimeSpan RetryInitialDelay { get; set; } = RetryOptions.Default.InitialDelay;

    /// <summary>The ceiling the retry doubling is capped at.</summary>
    public TimeSpan RetryMaxDelay { get; set; } = RetryOptions.Default.MaxDelay;

    /// <summary>How long any single connect attempt may take before it is abandoned.</summary>
    public TimeSpan RetryAttemptTimeout { get; set; } = RetryOptions.Default.AttemptTimeout;
}
