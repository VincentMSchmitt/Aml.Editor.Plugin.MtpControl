using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;
using Opc.Ua;
using Xunit;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

/// <summary>
/// A Local Discovery Server on the PEA's port answers GetEndpoints like a PEA would, but never opens a session.
/// </summary>
public class DiscoveryServerTests
{
    private static PeaConnectionOptions Options(string endpointUrl) => new(
        EndpointUrl: endpointUrl,
        SecurityMode: MessageSecurityMode.None,
        SecurityPolicyUri: SecurityPolicies.None,
        Identity: PeaUserIdentity.Anonymous,
        ApplicationName: "Aml.Editor.Plugin.MtpControl.Tests",
        SessionName: "DiscoveryServerTests",
        SessionTimeout: TimeSpan.FromSeconds(10),
        InitialConnect: new RetryOptions(3, TimeSpan.FromMilliseconds(1),
            TimeSpan.FromMilliseconds(2), TimeSpan.FromSeconds(5)),
        Subscription: SubscriptionOptions.Default,
        Pki: PkiPaths.Default);

    private static PeaModel Model() => MtpModelExtractor.Extract(FixtureLoader.StampingModule(), Mtp11Profile.Instance).Value!;

    [Fact]
    public async Task Connecting_to_a_discovery_server_fails_on_the_first_attempt_and_names_it()
    {
        using var server = new FakeDiscoveryServer();
        await using var connection = new PeaConnection(Options(server.EndpointUrl), TrustDeciders.AlwaysTrust());

        var error = await Assert.ThrowsAsync<PeaConnectionException>(
            () => connection.ConnectAsync(Model(), CancellationToken.None));

        Assert.Equal(1, connection.ConnectAttemptsMade);
        Assert.Equal(ConnectionPhase.Discovery, error.Phase);
        Assert.Contains(FakeDiscoveryServer.ApplicationUri, error.Message, StringComparison.Ordinal);
        Assert.Equal(ConnectionState.Faulted, connection.State);
    }

    [Fact]
    public async Task Discovering_policies_at_a_discovery_server_fails_and_names_it()
    {
        using var server = new FakeDiscoveryServer();

        var error = await Assert.ThrowsAsync<PeaConnectionException>(
            () => PeaConnection.DiscoverSecurityPoliciesAsync(server.EndpointUrl, CancellationToken.None));

        Assert.Equal(ConnectionPhase.Discovery, error.Phase);
        Assert.Contains(FakeDiscoveryServer.ApplicationUri, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Discovering_policies_at_a_PEA_lists_what_it_advertises()
    {
        using var server = new FakeDiscoveryServer(ApplicationType.Server);

        var policies = await PeaConnection.DiscoverSecurityPoliciesAsync(server.EndpointUrl, CancellationToken.None);

        Assert.Equal([(MessageSecurityMode.None, SecurityPolicies.None)], policies);
    }
}
