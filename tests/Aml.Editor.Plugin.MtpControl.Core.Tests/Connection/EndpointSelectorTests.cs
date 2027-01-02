using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Opc.Ua;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

public class EndpointSelectorTests
{
    private const string Url = "opc.tcp://127.0.0.1:4840";

    private static EndpointDescription Endpoint(
        MessageSecurityMode mode, string policy, ApplicationType type = ApplicationType.Server) => new()
        {
            SecurityMode = mode,
            SecurityPolicyUri = policy,
            Server = new ApplicationDescription { ApplicationUri = "urn:vDOS:UALocalDiscoveryServer", ApplicationType = type }
        };

    private static PeaConnectionException RefusalOfDiscoveryServerAt(string url) =>
        Assert.Throws<PeaConnectionException>(() => EndpointSelector.Select(
            [Endpoint(MessageSecurityMode.None, SecurityPolicies.None, ApplicationType.DiscoveryServer)],
            url, MessageSecurityMode.None, SecurityPolicies.None));

    [Fact]
    public void The_endpoint_with_the_requested_mode_and_policy_is_picked()
    {
        var wanted = Endpoint(MessageSecurityMode.Sign, SecurityPolicies.Basic256Sha256);

        var selected = EndpointSelector.Select(
            [
                Endpoint(MessageSecurityMode.None, SecurityPolicies.None),
                Endpoint(MessageSecurityMode.SignAndEncrypt, SecurityPolicies.Basic256Sha256),
                wanted
            ],
            Url, MessageSecurityMode.Sign, SecurityPolicies.Basic256Sha256);

        Assert.Same(wanted, selected);
    }

    [Fact]
    public void A_mode_that_is_not_advertised_is_refused_and_never_downgraded()
    {
        var error = Assert.Throws<PeaConnectionException>(() => EndpointSelector.Select(
            [Endpoint(MessageSecurityMode.None, SecurityPolicies.None)],
            Url, MessageSecurityMode.Sign, SecurityPolicies.Basic256Sha256));

        Assert.Equal(ConnectionPhase.Discovery, error.Phase);
        Assert.True(error.IsRetryable);
    }

    [Fact]
    public void A_discovery_server_is_refused_by_name_and_without_a_retry()
    {
        var error = RefusalOfDiscoveryServerAt("opc.tcp://192.168.0.1:4840");

        Assert.Equal(ConnectionPhase.Discovery, error.Phase);
        Assert.False(error.IsRetryable);
        Assert.Contains("urn:vDOS:UALocalDiscoveryServer", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("127.0.0.1", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("opc.tcp://localhost:4840", "opc.tcp://127.0.0.1:4840 ")]
    [InlineData("opc.tcp://LOCALHOST:4841/pea", "opc.tcp://127.0.0.1:4841/pea ")]
    public void A_discovery_server_at_localhost_comes_with_the_address_to_try(string url, string suggestion)
    {
        Assert.Contains(suggestion, RefusalOfDiscoveryServerAt(url).Message, StringComparison.Ordinal);
    }
}
