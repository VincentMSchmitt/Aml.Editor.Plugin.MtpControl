using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Opc.Ua;
using Opc.Ua.Client;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

/// <summary>
/// Against a real CODESYS Control Win V3 soft-PLC. DrillingModule.aml was exported from that exact
/// product, so with its project loaded these test the MTP against the server it came from.
/// </summary>
public class LiveConnectionTests
{
    /// <summary>
    /// CODESYS Control Win V3's free symbolic OPC UA server (the "Data Sources OPC UA Provider"
    /// component) advertises no secure endpoint at all — confirmed by inspecting its
    /// CODESYSControl.cfg, which has no SecurityPolicy/SecurityMode keys for [CmpOPCUAServer]. The
    /// full security surface (Sign/SignAndEncrypt, certificate trust) is a licensed, separately
    /// installed "CODESYS OPC UA Server" package, not present on this instance. Security-mode tests
    /// skip themselves rather than fail against an endpoint that structurally
    /// cannot offer what they ask for — see docs/manual-test.md.
    /// </summary>
    private static async Task<bool> ServerAdvertisesSecurityAsync()
    {
        using var discovery = DiscoveryClient.Create(new Uri(LiveServerFactAttribute.Endpoint!));
        var endpoints = await discovery.GetEndpointsAsync(null, CancellationToken.None);
        return endpoints.Any(e => e.SecurityMode != MessageSecurityMode.None);
    }

    private static PeaConnectionOptions Options(
        MessageSecurityMode mode = MessageSecurityMode.None,
        string? policy = null,
        PeaUserIdentity? identity = null) => new(
            EndpointUrl: LiveServerFactAttribute.Endpoint!,
            SecurityMode: mode,
            SecurityPolicyUri: policy ?? SecurityPolicies.None,
            Identity: identity ?? PeaUserIdentity.Anonymous,
            ApplicationName: "Aml.Editor.Plugin.MtpControl.Tests",
            SessionName: "MtpControlTests",
            SessionTimeout: TimeSpan.FromSeconds(60),
            InitialConnect: RetryOptions.Default with { Attempts = 1 },
            Subscription: SubscriptionOptions.Default,
            Pki: TestPki.Paths);

    /// <summary>
    /// Skips a test that needs DrillingModule's own variables when the server runs another project. A wrong
    /// identifier would look the same here, so the offline NodeResolutionTests and NodeIdResolverTests pin those.
    /// </summary>
    private static async Task SkipUnlessServerRunsDrillingModuleAsync(PeaConnection connection, PeaModel model)
    {
        try
        {
            await connection.ReadAsync(model.Services[0].Nodes["StateCur"], CancellationToken.None);
        }
        catch (ServiceResultException error) when (error.StatusCode == StatusCodes.BadNodeIdUnknown)
        {
            Assert.Skip("This server does not have the DrillingModule variables; load its project first.");
        }
    }

    private static PeaModel DrillingModule() =>
        MtpModelExtractor.Extract(FixtureLoader.DrillingModule(), Mtp11Profile.Instance).Value!;

    [LiveServerFact]
    public async Task It_connects_anonymously_with_no_security()
    {
        await using var connection = new PeaConnection(Options(), TrustDeciders.AlwaysTrust());

        var report = await connection.ConnectAsync(DrillingModule(), CancellationToken.None);

        Assert.Equal(ConnectionState.Connected, connection.State);
        Assert.NotEmpty(report.ByKey);
    }

    [LiveServerFact]
    public async Task It_connects_with_sign_and_encrypt()
    {
        Assert.SkipUnless(await ServerAdvertisesSecurityAsync(), "This server advertises no secure endpoint; see docs/manual-test.md.");

        await using var connection = new PeaConnection(
            Options(MessageSecurityMode.SignAndEncrypt, SecurityPolicies.Basic256Sha256),
            TrustDeciders.AlwaysTrust());

        await connection.ConnectAsync(DrillingModule(), CancellationToken.None);

        Assert.Equal(ConnectionState.Connected, connection.State);
    }

    [LiveServerFact]
    public async Task It_connects_with_sign_only()
    {
        Assert.SkipUnless(await ServerAdvertisesSecurityAsync(), "This server advertises no secure endpoint; see docs/manual-test.md.");

        await using var connection = new PeaConnection(
            Options(MessageSecurityMode.Sign, SecurityPolicies.Basic256Sha256),
            TrustDeciders.AlwaysTrust());

        await connection.ConnectAsync(DrillingModule(), CancellationToken.None);

        Assert.Equal(ConnectionState.Connected, connection.State);
    }

    [LiveServerFact]
    public async Task It_connects_with_a_username_identity()
    {
        // Credentials come from the environment so none are committed. Skips rather than fails
        // where the soft-PLC has no user configured, which is the CODESYS default.
        var user = Environment.GetEnvironmentVariable("MTPCONTROL_TEST_USER");
        var password = Environment.GetEnvironmentVariable("MTPCONTROL_TEST_PASSWORD");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(user), "Set MTPCONTROL_TEST_USER to test a username identity; see docs/manual-test.md step 8.");

        await using var connection = new PeaConnection(
            Options(MessageSecurityMode.SignAndEncrypt, SecurityPolicies.Basic256Sha256,
                new PeaUserIdentity.UserName(user, password ?? string.Empty)),
            TrustDeciders.AlwaysTrust());

        await connection.ConnectAsync(DrillingModule(), CancellationToken.None);

        Assert.Equal(ConnectionState.Connected, connection.State);
    }

    [LiveServerFact]
    public async Task Rejecting_the_server_certificate_fails_the_connection()
    {
        Assert.SkipUnless(await ServerAdvertisesSecurityAsync(), "This server advertises no secure endpoint; see docs/manual-test.md.");

        var decider = TrustDeciders.AlwaysReject();
        await using var connection = new PeaConnection(
            Options(MessageSecurityMode.SignAndEncrypt, SecurityPolicies.Basic256Sha256), decider);

        // If the certificate is already in the trusted store from an earlier run the decider is
        // never consulted; clear it first so this asserts what it claims to.
        PeaConnection.ClearTrustedPeerStore(TestPki.Paths);

        await Assert.ThrowsAnyAsync<Exception>(
            () => connection.ConnectAsync(DrillingModule(), CancellationToken.None));

        Assert.True(decider.Calls > 0, "the trust decider was never consulted");
        Assert.NotEqual(ConnectionState.Connected, connection.State);
    }

    [LiveServerFact]
    public async Task An_unadvertised_security_mode_fails_rather_than_downgrading()
    {
        // Ask for a policy no server advertises. The connection must fail, NOT silently pick another.
        await using var connection = new PeaConnection(
            Options(MessageSecurityMode.Sign, "http://example.invalid/UA/SecurityPolicy#Nonexistent"),
            TrustDeciders.AlwaysTrust());

        var error = await Assert.ThrowsAsync<PeaConnectionException>(
            () => connection.ConnectAsync(DrillingModule(), CancellationToken.None));

        Assert.Equal(ConnectionPhase.Discovery, error.Phase);
    }

    [LiveServerFact]
    public async Task The_baked_in_namespace_index_4_is_checked_against_the_live_table()
    {
        // DrillingModule bakes in index 4. This is the observation that replaces parent §4.3's
        // assumption about whether an exported index still means what the exporter meant.
        await using var connection = new PeaConnection(Options(), TrustDeciders.AlwaysTrust());

        var model = DrillingModule();
        var report = await connection.ConnectAsync(model, CancellationToken.None);
        await SkipUnlessServerRunsDrillingModuleAsync(connection, model);

        // Record what index 4 actually is, so a mismatch is visible in the failure message.
        var namespaces = connection.ServerNamespaces;
        Assert.True(report.UnresolvedCount == 0,
            $"{report.UnresolvedCount} node(s) failed to resolve; "
            + $"namespaces: {string.Join(", ", namespaces.Select((u, i) => $"{i}={u}"))}");
        Assert.Equal(report.ByKey.Count, report.ResolvedByBakedIndexCount);
    }

    [LiveServerFact]
    public async Task Disconnecting_returns_to_the_disconnected_state()
    {
        await using var connection = new PeaConnection(Options(), TrustDeciders.AlwaysTrust());
        await connection.ConnectAsync(DrillingModule(), CancellationToken.None);

        await connection.DisconnectAsync(CancellationToken.None);

        Assert.Equal(ConnectionState.Disconnected, connection.State);
    }

    [LiveServerFact]
    public async Task It_reads_StateCur_from_the_fixtures_own_nodes()
    {
        // The end-to-end proof that extraction and connection agree: these NodeIds came out of the
        // MTP, and this is the server the MTP was exported from.
        await using var connection = new PeaConnection(Options(), TrustDeciders.AlwaysTrust());
        var model = DrillingModule();
        await connection.ConnectAsync(model, CancellationToken.None);

        await SkipUnlessServerRunsDrillingModuleAsync(connection, model);

        var service = model.Services.First(s => s.Nodes.ContainsKey("StateCur"));
        var value = await connection.ReadAsync(service.Nodes["StateCur"], CancellationToken.None);

        Assert.True(StatusCode.IsGood(value.StatusCode),
            $"reading {service.DisplayName}/StateCur returned {value.StatusCode}");
        Assert.NotNull(value.Value);
    }

    [LiveServerFact]
    public async Task Writing_a_read_only_node_is_refused_before_reaching_the_server()
    {
        await using var connection = new PeaConnection(Options(), TrustDeciders.AlwaysTrust());
        var model = DrillingModule();
        await connection.ConnectAsync(model, CancellationToken.None);

        var service = model.Services.First(s => s.Nodes.ContainsKey("StateCur"));

        await Assert.ThrowsAsync<CommandNotPermittedException>(
            () => connection.WriteAsync(service.Nodes["StateCur"], (uint)1, CancellationToken.None));
    }

    [LiveServerFact]
    public async Task It_subscribes_and_receives_at_least_one_value()
    {
        await using var connection = new PeaConnection(Options(), TrustDeciders.AlwaysTrust());
        var model = DrillingModule();
        await connection.ConnectAsync(model, CancellationToken.None);

        await SkipUnlessServerRunsDrillingModuleAsync(connection, model);

        var service = model.Services.First(s => s.Nodes.ContainsKey("StateCur"));
        var received = new TaskCompletionSource<DataValue>();

        await using var handle = await connection.SubscribeAsync(
            [service.Nodes["StateCur"]],
            (_, value) => received.TrySetResult(value),
            CancellationToken.None);

        Assert.Single(handle.Monitored);

        var completed = await Task.WhenAny(received.Task, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.Same(received.Task, completed);
        Assert.True(StatusCode.IsGood(received.Task.Result.StatusCode));
    }
}
