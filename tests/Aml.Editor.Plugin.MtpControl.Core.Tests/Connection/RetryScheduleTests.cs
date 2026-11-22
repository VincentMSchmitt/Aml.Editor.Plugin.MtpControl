using Aml.Editor.Plugin.MtpControl.Core.Connection;
using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Opc.Ua;
using Xunit;
using Aml.Editor.Plugin.MtpControl.Core.Mtp.Profiles;

namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Connection;

public class RetryScheduleTests
{
    private static PeaConnectionOptions Unreachable(int attempts) => new(
        // Port 1 is reserved and nothing listens there, so every attempt fails fast.
        EndpointUrl: "opc.tcp://127.0.0.1:1",
        SecurityMode: MessageSecurityMode.None,
        SecurityPolicyUri: SecurityPolicies.None,
        Identity: PeaUserIdentity.Anonymous,
        ApplicationName: "Aml.Editor.Plugin.MtpControl.Tests",
        SessionName: "RetryTests",
        SessionTimeout: TimeSpan.FromSeconds(10),
        InitialConnect: new RetryOptions(attempts, TimeSpan.FromMilliseconds(1),
            TimeSpan.FromMilliseconds(2), TimeSpan.FromSeconds(3)),
        Subscription: SubscriptionOptions.Default,
        Pki: PkiPaths.Default);

    private static PeaModel Model() => MtpModelExtractor.Extract(FixtureLoader.StampingModule(), Mtp11Profile.Instance).Value!;

    [Fact]
    public async Task An_unreachable_endpoint_ends_faulted_after_exhausting_its_attempts()
    {
        await using var connection = new PeaConnection(Unreachable(2), TrustDeciders.AlwaysTrust());
        var states = new List<ConnectionState>();
        connection.StateChanged += (_, e) => states.Add(e.State);

        await Assert.ThrowsAsync<PeaConnectionException>(
            () => connection.ConnectAsync(Model(), CancellationToken.None));

        Assert.Equal(ConnectionState.Faulted, connection.State);
        Assert.Contains(ConnectionState.Connecting, states);
    }

    [Fact]
    public async Task The_reported_attempt_count_matches_the_configured_one()
    {
        await using var connection = new PeaConnection(Unreachable(3), TrustDeciders.AlwaysTrust());

        var error = await Assert.ThrowsAsync<PeaConnectionException>(
            () => connection.ConnectAsync(Model(), CancellationToken.None));

        Assert.Equal(3, connection.ConnectAttemptsMade);
        Assert.Contains("3", error.Message);
    }

    [Fact]
    public async Task Cancelling_stops_the_retry_loop_promptly()
    {
        await using var connection = new PeaConnection(
            Unreachable(50) with
            {
                InitialConnect = new RetryOptions(
                50, TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3))
            },
            TrustDeciders.AlwaysTrust());

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => connection.ConnectAsync(Model(), cts.Token));

        Assert.True(connection.ConnectAttemptsMade < 50);
    }

    [Fact]
    public void Delays_are_independent_of_the_reconnect_period()
    {
        // Parent §4.4: the two mechanisms must not share a schedule. A patient initial backoff
        // must never throttle recovery from a transient drop.
        var options = SubscriptionOptions.Default with { ReconnectPeriod = TimeSpan.FromSeconds(5) };
        var retry = RetryOptions.Default with
        {
            InitialDelay = TimeSpan.FromMinutes(1),
            MaxDelay = TimeSpan.FromMinutes(5)
        };

        Assert.All(retry.Delays(), d => Assert.True(d > options.ReconnectPeriod));
    }
}
