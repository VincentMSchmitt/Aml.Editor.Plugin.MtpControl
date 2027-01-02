using Opc.Ua;

namespace Aml.Editor.Plugin.MtpControl.Core.Connection;

/// <summary>
/// Judges a GetEndpoints reply: whether a PEA sent it at all, and which of its endpoints to connect to. Pure, so
/// it is tested without a server.
/// </summary>
public static class EndpointSelector
{
    /// <summary>
    /// Picks the endpoint matching the requested mode AND policy. <c>CoreClientUtils.SelectEndpoint</c> is
    /// deliberately not used: it auto-picks the most secure endpoint, which is the silent downgrade this method
    /// exists to refuse.
    /// </summary>
    /// <param name="endpoints">What the server advertises.</param>
    /// <param name="endpointUrl">The endpoint that was asked, for the message.</param>
    /// <param name="securityMode">The requested security mode.</param>
    /// <param name="securityPolicyUri">The requested security policy.</param>
    /// <returns>The first endpoint with exactly this mode and policy.</returns>
    /// <exception cref="PeaConnectionException">A discovery server answered, or no endpoint matches.</exception>
    public static EndpointDescription Select(
        EndpointDescriptionCollection endpoints,
        string endpointUrl,
        MessageSecurityMode securityMode,
        string securityPolicyUri)
    {
        RefuseDiscoveryServer(endpoints, endpointUrl);

        var match = endpoints.FirstOrDefault(e =>
            e.SecurityMode == securityMode
            && string.Equals(e.SecurityPolicyUri, securityPolicyUri, StringComparison.Ordinal));

        if (match is not null) return match;

        var advertised = endpoints.Count == 0
            ? "none"
            : string.Join(", ", endpoints.Select(e => $"{e.SecurityMode}/{e.SecurityPolicyUri}"));

        throw new PeaConnectionException(
            ConnectionPhase.Discovery,
            $"{endpointUrl} does not advertise security mode {securityMode} with "
            + $"policy '{securityPolicyUri}'. Advertised: {advertised}. "
            + "Connecting with a weaker mode than requested is refused.");
    }

    /// <summary>
    /// Throws when a Local Discovery Server sent the reply. It answers GetEndpoints like a PEA, but never opens a
    /// session, so connecting would end in an unexplained <c>BadSecureChannelClosed</c>.
    /// </summary>
    /// <param name="endpoints">What the server advertises.</param>
    /// <param name="endpointUrl">The endpoint that was asked, for the message and its hint.</param>
    /// <exception cref="PeaConnectionException">A discovery server answered. Not retryable.</exception>
    public static void RefuseDiscoveryServer(EndpointDescriptionCollection endpoints, string endpointUrl)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var discoveryServer = endpoints
            .Select(e => e.Server)
            .FirstOrDefault(s => s?.ApplicationType == ApplicationType.DiscoveryServer);

        if (discoveryServer is null) return;

        throw new PeaConnectionException(
            ConnectionPhase.Discovery,
            $"{endpointUrl} is answered by an OPC UA Local Discovery Server ({discoveryServer.ApplicationUri}), "
            + $"not by the PEA. {Remedy(endpointUrl)}",
            isRetryable: false);
    }

    private static string Remedy(string endpointUrl)
    {
        var url = new UriBuilder(endpointUrl);
        if (!string.Equals(url.Host, "localhost", StringComparison.OrdinalIgnoreCase))
            return "Use the address the PEA's own server listens on, or stop the discovery server.";

        url.Host = "127.0.0.1";
        return $"Try {url.Uri.ToString().TrimEnd('/')} instead of localhost, or stop the discovery server.";
    }
}
