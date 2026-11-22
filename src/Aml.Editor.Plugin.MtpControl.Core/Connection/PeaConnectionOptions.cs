using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// Everything needed to open a session. Nothing is hardcoded elsewhere; parent §5's settings window
/// eventually edits every field here.
/// </summary>
public sealed record PeaConnectionOptions(
    string EndpointUrl,
    MessageSecurityMode SecurityMode,
    string SecurityPolicyUri,
    PeaUserIdentity Identity,
    string ApplicationName,
    string SessionName,
    TimeSpan SessionTimeout,
    RetryOptions InitialConnect,
    SubscriptionOptions Subscription,
    PkiPaths Pki)
{
    /// <summary>
    /// Checks the options are internally consistent, so a bad combination fails here with a clear
    /// message rather than at the server after a round trip.
    /// </summary>
    /// <exception cref="ArgumentException">A field is missing, malformed, or contradicts another.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(EndpointUrl))
            throw new ArgumentException("EndpointUrl is required.", nameof(EndpointUrl));

        if (!Uri.TryCreate(EndpointUrl, UriKind.Absolute, out var uri)
            || !uri.Scheme.Equals("opc.tcp", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(
                $"EndpointUrl '{EndpointUrl}' is not an absolute opc.tcp:// URL.", nameof(EndpointUrl));

        if (string.IsNullOrWhiteSpace(ApplicationName))
            throw new ArgumentException("ApplicationName is required.", nameof(ApplicationName));

        if (string.IsNullOrWhiteSpace(SessionName))
            throw new ArgumentException("SessionName is required.", nameof(SessionName));

        if (SessionTimeout <= TimeSpan.Zero)
            throw new ArgumentException("SessionTimeout must be positive.", nameof(SessionTimeout));

        // A mode/policy mismatch is rejected here rather than at the server, because the failure
        // message is far clearer before a round trip.
        var policyIsNone = string.IsNullOrEmpty(SecurityPolicyUri)
            || SecurityPolicyUri == SecurityPolicies.None;

        if (SecurityMode == MessageSecurityMode.None && !policyIsNone)
            throw new ArgumentException(
                $"Security mode None cannot be combined with policy '{SecurityPolicyUri}'.",
                nameof(SecurityPolicyUri));

        if (SecurityMode != MessageSecurityMode.None && policyIsNone)
            throw new ArgumentException(
                $"Security mode {SecurityMode} requires a real security policy.",
                nameof(SecurityPolicyUri));

        if (Identity is PeaUserIdentity.UserName { User: var user } && string.IsNullOrWhiteSpace(user))
            throw new ArgumentException("A username identity requires a user name.", nameof(Identity));

        InitialConnect.Validate();
        Subscription.Validate();
    }
}
